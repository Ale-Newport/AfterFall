using Afterfall.Domain.Audio;
using UnityEngine;

namespace Afterfall.Presentation
{
    public sealed partial class AppSettings
    {
        /// <summary>The volume of each group of sounds under the master volume; 0 turns a group off.</summary>
        public float EffectsVolume = 1f, VoicesVolume = 1f, VehiclesVolume = 0.9f, AmbienceVolume = 0.8f, MusicVolume = 0.55f, RadioVolume = 0.8f, InterfaceVolume = 0.8f;

        public float BusVolume(SoundBus bus)
        {
            switch (bus)
            {
                case SoundBus.Voices: return VoicesVolume;
                case SoundBus.Vehicles: return VehiclesVolume;
                case SoundBus.Ambience: return AmbienceVolume;
                case SoundBus.Music: return MusicVolume;
                case SoundBus.Radio: return RadioVolume;
                case SoundBus.Interface: return InterfaceVolume;
                default: return EffectsVolume;
            }
        }

        partial void LoadSound()
        {
            EffectsVolume = Volume("effects", EffectsVolume);
            VoicesVolume = Volume("voices", VoicesVolume);
            VehiclesVolume = Volume("vehicles", VehiclesVolume);
            AmbienceVolume = Volume("ambience", AmbienceVolume);
            MusicVolume = Volume("music", MusicVolume);
            RadioVolume = Volume("radio", RadioVolume);
            InterfaceVolume = Volume("interface", InterfaceVolume);
        }

        private static float Volume(string group, float usual) => Mathf.Clamp01(PlayerPrefs.GetFloat(Prefix + "volume." + group, usual));

        partial void SaveSound()
        {
            PlayerPrefs.SetFloat(Prefix + "volume.effects", EffectsVolume);
            PlayerPrefs.SetFloat(Prefix + "volume.voices", VoicesVolume);
            PlayerPrefs.SetFloat(Prefix + "volume.vehicles", VehiclesVolume);
            PlayerPrefs.SetFloat(Prefix + "volume.ambience", AmbienceVolume);
            PlayerPrefs.SetFloat(Prefix + "volume.music", MusicVolume);
            PlayerPrefs.SetFloat(Prefix + "volume.radio", RadioVolume);
            PlayerPrefs.SetFloat(Prefix + "volume.interface", InterfaceVolume);
        }
    }
}
