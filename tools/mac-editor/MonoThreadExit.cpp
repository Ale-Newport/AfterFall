// AFTERFALL Editor only. Unity 6000.3.28f1 on Apple silicon.
// On Darwin the C++ thread-local destructors run while Mono's small thread ID
// is still live. The later pthread key destructor can already see -1 instead.
// Detach on the owning thread, using Mono's normal unregister path, before that
// happens. Never run managed callbacks or Unity APIs from the destructor.
#include <atomic>
#include <cstddef>
#include <cstring>
#include <dlfcn.h>
#include <pthread.h>
#include <IUnityLog.h>
#include <IUnityProfilerCallbacks.h>

namespace
{
    struct MonoApi
    {
        void* (*current)();
        int (*smallId)();
        void (*detach)();
    };

    // The Editor can preload the plug-in before it loads Mono. Resolve once the
    // loader thread starts. Never load a second runtime or use a different ABI.
    const MonoApi* ResolveMono()
    {
        void* lib = dlopen("libmonobdwgc-2.0.dylib", RTLD_NOLOAD | RTLD_NOW);
        if (!lib) return nullptr;

        auto version = reinterpret_cast<char* (*)()>(dlsym(lib, "mono_get_runtime_build_info"));
        auto release = reinterpret_cast<void (*)(void*)>(dlsym(lib, "mono_free"));
        if (!version || !release) return nullptr;
        char* info = version();
        if (!info) return nullptr;
        bool supported = std::strcmp(info, "6.13.0 (explicit/7b6365aa)") == 0;
        release(info);
        if (!supported) return nullptr;

        static const MonoApi api = {
            reinterpret_cast<void* (*)()>(dlsym(lib, "mono_thread_info_current_unchecked")),
            reinterpret_cast<int (*)()>(dlsym(lib, "mono_thread_info_get_small_id")),
            reinterpret_cast<void (*)()>(dlsym(lib, "mono_thread_info_detach"))
        };
        return api.current && api.smallId && api.detach ? &api : nullptr;
    }

    std::atomic<const MonoApi*> runtime{nullptr};
    IUnityProfilerCallbacks* profiler = nullptr;

    struct ThreadExit
    {
        ~ThreadExit()
        {
            const MonoApi* mono = runtime.load();
            // The thread may never have entered Mono or may have detached itself.
            if (mono && mono->current() && mono->smallId() >= 0)
                mono->detach();
        }
    };

    void ObserveCurrentThread()
    {
        if (pthread_main_np()) return;
        static thread_local ThreadExit cleanup;
        (void)cleanup;
    }

    // RegisterCreateThreadCallback reports existing workers on the registering
    // thread. Remember those IDs until each worker emits its own Idle event.
    std::atomic<UnityProfilerThreadId> workers[128]{};

    void UNITY_INTERFACE_API ThreadCreated(const UnityProfilerThreadDesc* desc, void*)
    {
        if (!desc->groupName || !desc->name) return;
        if (std::strcmp(desc->groupName, "Loading") == 0 && std::strcmp(desc->name, "PreloadManager") == 0)
        {
            static const MonoApi* api = ResolveMono();
            runtime.store(api);
            if (desc->threadId == reinterpret_cast<uintptr_t>(pthread_self())) ObserveCurrentThread();
            return;
        }
        // The Editor's analytics dispatcher can enter Mono on a CloudJob worker
        // during a build. That worker can exit before batch shutdown starts.
        if (std::strcmp(desc->groupName, "Job") != 0 &&
            std::strcmp(desc->groupName, "Background Job") != 0 &&
            std::strcmp(desc->groupName, "CloudJob") != 0) return;
        if (desc->threadId == reinterpret_cast<uintptr_t>(pthread_self()))
        {
            ObserveCurrentThread();
            return;
        }
        for (auto& worker : workers)
        {
            UnityProfilerThreadId empty = 0;
            if (worker.compare_exchange_strong(empty, desc->threadId) || empty == desc->threadId) break;
        }
    }

    void UNITY_INTERFACE_API Idle(const UnityProfilerMarkerDesc*, UnityProfilerMarkerEventType,
                                  uint16_t, const UnityProfilerMarkerData*, void*)
    {
        static thread_local bool checked;
        if (checked) return;
        checked = true;
        const auto id = reinterpret_cast<uintptr_t>(pthread_self());
        for (auto& worker : workers)
        {
            if (worker.load() != id) continue;
            worker.store(0);
            ObserveCurrentThread();
            break;
        }
    }

    void UNITY_INTERFACE_API MarkerCreated(const UnityProfilerMarkerDesc* marker, void*)
    {
        if (std::strcmp(marker->name, "Idle") == 0)
            profiler->RegisterMarkerEventCallback(marker, Idle, nullptr);
    }
}

extern "C" void UNITY_INTERFACE_EXPORT UNITY_INTERFACE_API UnityPluginUnload()
{
    if (!profiler) return;
    profiler->UnregisterCreateThreadCallback(ThreadCreated, nullptr);
    profiler->UnregisterCreateMarkerCallback(MarkerCreated, nullptr);
    profiler->UnregisterMarkerEventCallback(nullptr, Idle, nullptr);
    runtime.store(nullptr);
    profiler = nullptr;
}

extern "C" void UNITY_INTERFACE_EXPORT UNITY_INTERFACE_API UnityPluginLoad(IUnityInterfaces* interfaces)
{
    if (profiler) return;
    profiler = interfaces->Get<IUnityProfilerCallbacks>();
    auto log = interfaces->Get<IUnityLog>();
    if (!profiler || profiler->RegisterCreateThreadCallback(ThreadCreated, nullptr) != 0 ||
        profiler->RegisterCreateMarkerCallback(MarkerCreated, nullptr) != 0)
    {
        UnityPluginUnload();
        if (log) UNITY_LOG_ERROR(log, "[Afterfall] Could not register the Mac Editor thread callbacks.");
        return;
    }
    if (log) UNITY_LOG(log, "[Afterfall] Mac Editor thread callbacks registered.");
}
