#include <chrono>
#include <cmath>
#include <iostream>
#include <vector>
#include "ozz/animation/runtime/animation.h"
#include "ozz/animation/runtime/local_to_model_job.h"
#include "ozz/animation/runtime/sampling_job.h"
#include "ozz/animation/runtime/skeleton.h"
#include "ozz/base/io/archive.h"
#include "ozz/base/io/stream.h"
#include "ozz/base/maths/soa_transform.h"

template <typename T> bool Load(const char* path, T& object) {
    ozz::io::File file(path, "rb");
    if (!file.opened()) return false;
    ozz::io::IArchive archive(&file);
    if (!archive.TestTag<T>()) return false;
    archive >> object;
    return true;
}

int main(int argc, char** argv) {
    ozz::animation::Skeleton skeleton;
    ozz::animation::Animation animation;
    if (argc != 3 || !Load(argv[1], skeleton) || !Load(argv[2], animation) ||
        skeleton.num_joints() != animation.num_tracks() || animation.duration() <= 0) return 1;
    for (int actors : {1, 32, 128, 512}) {
        std::vector<ozz::animation::SamplingJob::Context> contexts(actors);
        for (auto& context : contexts) context.Resize(skeleton.num_joints());
        std::vector<ozz::math::SoaTransform> local(skeleton.num_soa_joints());
        std::vector<ozz::math::Float4x4> model(skeleton.num_joints());
        ozz::animation::SamplingJob sample;
        sample.animation = &animation;
        sample.output = ozz::make_span(local);
        ozz::animation::LocalToModelJob pose;
        pose.skeleton = &skeleton;
        pose.input = ozz::make_span(local);
        pose.output = ozz::make_span(model);
        const auto start = std::chrono::steady_clock::now();
        for (int frame = 0; frame < 600; ++frame) {
            for (int actor = 0; actor < actors; ++actor) {
                sample.context = &contexts[actor];
                sample.ratio = std::fmod(frame / (60.f * animation.duration()) + actor * .037f, 1.f);
                if (!sample.Run() || !pose.Run()) return 2;
            }
        }
        const auto elapsed = std::chrono::steady_clock::now() - start;
        std::cout << actors << " actors, " << animation.num_tracks() << " tracks, "
                  << std::chrono::duration<double, std::milli>(elapsed).count() / 600 << " ms/frame\n";
    }
}
