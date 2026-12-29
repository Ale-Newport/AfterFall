# Effekseer world effects

The official EffekseerForUnity 1.80.8 release supplies the MIT-licensed runtime, editor importer, shaders, native desktop plugins and URP renderer feature in `Assets/Effekseer`. Both project renderers include the feature. The player uses the Unity renderer with the raster render-graph pass. The upstream stereo renderer requires Unity's VR module to compile. [Official Unity integration](https://github.com/effekseer/EffekseerForUnity)

`WorldEffects.Impact` handles a visual request from a vehicle contact in presentation space. PhysX and the vehicle domain still determine the crash and damage. One original effect emits up to 18 grit sprites from a shared texture, fades them over their lifetime and scales the burst with the impact. Requests outside the profile distance (40–100 m) or with fewer than 24 free instances are culled. The global pool allows 512 instances and 512 squares. Distortion and depth sampling are disabled for this effect.

The local Unity 6 compatibility change retains `new` on the private `EffekseerSoundInstance.audio` field only in the Editor, where Unity exposes the obsolete base property. The standalone player strips that property. This avoids CS0108 in the Editor and CS0109 in the player without changing the field name or lifetime.

Edit `ImpactDust.efkproj` and its soft alpha sprite in Resources/Effects. Unity's Effekseer importer compiles the project to the adjacent effect asset. Save assets after reimport. The tour fires the effect, checks its returned handle and takes a screenshot. The macOS library runs on the development Apple silicon player. Windows x64 and Linux x64 plugins are present. Those players need separate verification. The package contains no mobile runtime binaries.


## Smoke and embers

Embers (`WorldEffects.Sparks`) come from Effekseer: seven additive particles from the shared grit sprite. Smoke does not. A sprite of a fixed color takes no part in the light of the hour, and by night it stood pale against the dark road. `WorldEffects.Smoke` (a tailpipe, with rate and size following the revs; a broken engine; a barrel) lets go puffs of the same kind as the chimneys do, which `Puffs.shader` lights with the sky, the sun or moon and the room they are in. Both use the same distance check, and neither modifies simulation state.

Run a packaged player with `-afterfall-tour /tmp/afterfall-effects -afterfall-tour-effects -screen-width 1920 -screen-height 1080 -screen-fullscreen 0` for the stress scene. At the same camp on the M2 Max, the four-second idle sample measured a median 8.3 ms and P95 9.5 ms. This was measured when smoke still came from the particle pool. The second sample accepted 250 repeated smoke and ember bursts at five emitters, with a median 8.3 ms and P95 9.5 ms. Average GPU time changed from 5.15 to 5.22 ms. The pool dropped to zero free instances and recovered to its initial 512 after three seconds. A separate check confirmed distance culling. One run on a capped display cannot determine the cost of a larger library or sustained saturation. [Player capture of the test emitters](../media/reconstruction/furnace-effects.jpg)
