# ozz-animation crowd experiment

The game drives its rigs from sampled CMU controls and procedural IK. The prototype exports the actual walk, run, standing idle and infected limp from Resources/Characters/Motion as glTF, converts each with gltf2ozz, and loads the resulting animation and skeleton in a native runtime harness. Each actor owns a sampling context. A shared buffer feeds the local-to-model job. [ozz-animation 0.17.0, MIT](https://github.com/guillaumeblanc/ozz-animation/releases/tag/0.17.0)

```sh
tools/integrations/ozz/crowd.sh /path/to/ozz-animation-0.17.0 /tmp/afterfall-ozz-build /tmp/afterfall-crowd
"$UNITY" -batchmode -quit -projectPath . -executeMethod Afterfall.EditorTools.ReconstructionBenchmarks.Run -logFile Logs/physics-gait.log
```

The shell driver builds Release with CMake and a C++17 compiler on macOS or Linux. Each archive has nine control joints. The skeleton is 614 bytes. The walk, run, idle and limp animations occupy 3,362, 3,928, 6,002 and 3,380 bytes respectively. These sizes exclude textures and skinning data. Both harnesses advance 600 frames at 60 Hz with staggered actor phases.

| Actors | Native walk sampling and local-to-model, ms/frame | Unity editor GaitClips and nine control matrices, ms/frame |
|---:|---:|---:|
| 1 | 0.00030 | 0.00256 |
| 32 | 0.00858 | 0.05590 |
| 128 | 0.03511 | 0.22606 |
| 512 | 0.14094 | 0.93074 |

Native sampling cost less for this control skeleton on the M2 Max. The comparison uses release C++ and the editor's managed runtime. It omits native/managed transfer, avatar retargeting, blending, feet and hand IK, skinning and rendering. Keep the existing character controller and action timings. A production crowd adapter needs a representative pose-quality and end-to-end player measurement first. There is no ozz binary in the player.


## Unity Animator playback

The batch editor also runs the same walk as a generic AnimationClip on nine transforms with a separate Animator per actor. One manually evaluated PlayableGraph drives all outputs at 60 Hz for 600 frames. The benchmark verifies that an animated foot target moves before timing. The source bakes the project's translations and quaternion rotations into the clip and creates a hierarchy matching the ozz exporter. Each crowd starts with staggered actor phases.

| Actors | Unity Animator ms/frame | ozz native walk ms/frame |
|---:|---:|---:|
| 1 | 0.01417 | 0.00030 |
| 32 | 0.07537 | 0.00858 |
| 128 | 0.14547 | 0.03511 |
| 512 | 0.41949 | 0.14094 |

Run the editor with `-executeMethod Afterfall.EditorTools.AnimatorCrowdBenchmark.Run`. Animator writes its transforms inside Unity. The native prototype stops at model-space matrices. Skinning, command transfer, equipment alignment and locomotion blending remain outside both runs. The existing runtime retains its animation controller and IK.
