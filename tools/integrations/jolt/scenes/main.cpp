#include <Jolt/Jolt.h>
#include <Jolt/RegisterTypes.h>
#include <Jolt/Core/Factory.h>
#include <Jolt/Core/JobSystemSingleThreaded.h>
#include <Jolt/Core/TempAllocator.h>
#include <Jolt/Physics/PhysicsSystem.h>
#include <Jolt/Physics/Body/BodyCreationSettings.h>
#include <Jolt/Physics/Collision/BroadPhase/BroadPhaseLayerInterfaceTable.h>
#include <Jolt/Physics/Collision/BroadPhase/ObjectVsBroadPhaseLayerFilterTable.h>
#include <Jolt/Physics/Collision/ObjectLayerPairFilterTable.h>
#include <Jolt/Physics/Collision/Shape/BoxShape.h>
#include <Jolt/Physics/Collision/Shape/SphereShape.h>
#include <Jolt/Physics/Constraints/PointConstraint.h>
#include <algorithm>
#include <chrono>
#include <cmath>
#include <cstring>
#include <filesystem>
#include <fstream>
#include <iostream>
#include <sstream>
#include <stdexcept>
#include <vector>

using namespace JPH;

static void run(const std::filesystem::path &path) {
    BroadPhaseLayerInterfaceTable broad(2, 2);
    broad.MapObjectToBroadPhaseLayer(0, BroadPhaseLayer(0));
    broad.MapObjectToBroadPhaseLayer(1, BroadPhaseLayer(1));
    ObjectLayerPairFilterTable pairs(2);
    pairs.EnableCollision(0, 1);
    pairs.EnableCollision(1, 1);
    ObjectVsBroadPhaseLayerFilterTable filter(broad, 2, pairs, 2);
    TempAllocatorImpl allocator(16 * 1024 * 1024);
    JobSystemSingleThreaded jobs(cMaxPhysicsJobs);
    PhysicsSystem physics;
    physics.Init(1024, 0, 8192, 4096, broad, filter, pairs);
    auto &bodies = physics.GetBodyInterface();
    std::vector<BodyID> ids, moving;
    std::ifstream input(path);
    if (!input) throw std::runtime_error("Cannot open workload");
    std::string line;
    while (std::getline(input, line)) {
        std::istringstream values(line);
        std::string kind;
        values >> kind;
        if (kind == "joint") {
            int a, b;
            float x, y, z;
            if (!(values >> a >> b >> x >> y >> z)) throw std::runtime_error("Invalid joint");
            PointConstraintSettings joint;
            joint.mPoint1 = joint.mPoint2 = RVec3(x, y, z);
            const auto &locks = physics.GetBodyLockInterfaceNoLock();
            physics.AddConstraint(joint.Create(*locks.TryGetBody(ids.at(a)), *locks.TryGetBody(ids.at(b))));
            continue;
        }
        float x, y, z, sx, sy, sz, mass, vx, vy, vz;
        int continuous;
        if (!(values >> x >> y >> z >> sx >> sy >> sz >> mass >> vx >> vy >> vz >> continuous))
            throw std::runtime_error("Invalid body");
        RefConst<Shape> shape;
        if (kind == "sphere") shape = new SphereShape(sx / 2);
        else if (kind == "box") shape = new BoxShape(Vec3(sx, sy, sz) * .5f);
        else throw std::runtime_error("Unsupported geometry");
        BodyCreationSettings settings(shape, RVec3(x,y,z), Quat::sIdentity(),
                                      mass > 0 ? EMotionType::Dynamic : EMotionType::Static, mass > 0 ? 1 : 0);
        settings.mAllowSleeping = false;
        settings.mFriction = .5f;
        settings.mLinearDamping = 0;
        settings.mAngularDamping = .05f;
        settings.mLinearVelocity = Vec3(vx, vy, vz);
        if (mass > 0) {
            settings.mOverrideMassProperties = EOverrideMassProperties::CalculateInertia;
            settings.mMassPropertiesOverride.mMass = mass;
            if (continuous) settings.mMotionQuality = EMotionQuality::LinearCast;
        }
        auto id = bodies.CreateAndAddBody(settings, mass > 0 ? EActivation::Activate : EActivation::DontActivate);
        ids.push_back(id);
        if (mass > 0) moving.push_back(id);
    }
    physics.OptimizeBroadPhase();
    auto start = std::chrono::steady_clock::now();
    for (int step = 0; step < 240; ++step)
        if (physics.Update(1.f / 60.f, 1, &allocator, &jobs) != EPhysicsUpdateError::None)
            throw std::runtime_error("Solver capacity exhausted");
    double ms = std::chrono::duration<double,std::milli>(std::chrono::steady_clock::now()-start).count() / 240;
    float minY = 1000, maxZ = -1000;
    unsigned int hash = 2166136261u;
    for (auto id : moving) {
        auto p = bodies.GetPosition(id);
        minY = std::min(minY, p.GetY());
        maxZ = std::max(maxZ, p.GetZ());
        for (float coordinate : {p.GetX(), p.GetY(), p.GetZ()}) {
            if (!std::isfinite(coordinate)) throw std::runtime_error("Non-finite position");
            uint32_t bits;
            std::memcpy(&bits, &coordinate, sizeof(bits));
            hash = (hash ^ bits) * 16777619u;
        }
    }
    std::string scene = path.stem().string();
    std::cout << scene << " bodies=" << moving.size() << " ms=" << ms << " minY=" << minY
              << " maxZ=" << maxZ << " hash=" << hash << '\n';
    if (moving.empty() || minY < -.15f ||
        ((scene == "chassis_barrier" || scene == "continuous_ball" || scene == "thrown_props") && maxZ > .15f))
        throw std::runtime_error("Body passed a floor or barrier");
}

int main(int argc, char **argv) {
    if (argc < 2) return 2;
    RegisterDefaultAllocator();
    Factory::sInstance = new Factory();
    RegisterTypes();
    for (int i = 1; i < argc; ++i)
        for (int repeat = 0; repeat < 3; ++repeat) run(argv[i]);
    UnregisterTypes();
    delete Factory::sInstance;
    Factory::sInstance = nullptr;
}
