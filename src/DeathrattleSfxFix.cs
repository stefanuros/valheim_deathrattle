using System;
using System.Collections;
using System.IO;
using System.Reflection;
using System.Text;
using BepInEx;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Audio;

namespace DeathrattleSfxFix
{
    [BepInPlugin(PluginGuid, PluginName, PluginVersion)]
    [BepInDependency("com.server.deathrattle")]
    public class DeathrattleSfxFixPlugin : BaseUnityPlugin
    {
        public const string PluginGuid = "com.stefanuros.deathrattle.sfxfix";
        public const string PluginName = "Deathrattle SFX Fix";
        public const string PluginVersion = "1.3.0";
        private const string DeathBellResourceName = "DeathrattleSfxFix.death_bell.wav";

        private static ManualLogSource _log;
        private static MethodInfo _sourceMethod;
        private static FieldInfo _clipField;
        private static FieldInfo _layerClipField;
        private static AudioClip _deathBellClip;
        private static bool _loggedRouting;
        private static bool _loggedAudioReplacement;
        private static bool _inRemoteDeathRpc;
        private Harmony _harmony;

        private void Awake()
        {
            _log = Logger;
            _harmony = new Harmony(PluginGuid);

            Type targetType = AccessTools.TypeByName("Deathrattle.DeathrattlePlugin");
            if (targetType == null)
            {
                _log.LogWarning("Deathrattle.DeathrattlePlugin was not found; patches not applied.");
                return;
            }

            _sourceMethod = AccessTools.Method(targetType, "Source");
            _clipField = AccessTools.Field(targetType, "_clip");
            _layerClipField = AccessTools.Field(targetType, "_layerClip");
            EnsureDeathBellAudio();

            MethodInfo playMethod = AccessTools.Method(targetType, "Play");
            MethodInfo beamRoutineMethod = AccessTools.Method(targetType, "BeamRoutine");
            MethodInfo showMessageMethod = AccessTools.Method(targetType, "ShowMessage");

            Type rpcPatchType = AccessTools.TypeByName("Deathrattle.Game_Start_Patch");
            MethodInfo rpcPlayerDiedMethod = rpcPatchType != null
                ? AccessTools.Method(rpcPatchType, "RPC_PlayerDied")
                : null;

            int patchedCount = 0;

            if (playMethod != null)
            {
                MethodInfo prefix = AccessTools.Method(typeof(DeathrattleSfxFixPlugin), "PlayPrefix");
                _harmony.Patch(playMethod, prefix: new HarmonyMethod(prefix));
                patchedCount++;
            }

            if (_sourceMethod != null)
            {
                MethodInfo postfix = AccessTools.Method(typeof(DeathrattleSfxFixPlugin), "SourcePostfix");
                _harmony.Patch(_sourceMethod, postfix: new HarmonyMethod(postfix));
                patchedCount++;
            }

            if (beamRoutineMethod != null)
            {
                MethodInfo beamPrefix = AccessTools.Method(typeof(DeathrattleSfxFixPlugin), "BeamRoutinePrefix");
                _harmony.Patch(beamRoutineMethod, prefix: new HarmonyMethod(beamPrefix));
                patchedCount++;
            }

            if (showMessageMethod != null)
            {
                MethodInfo showMessagePrefix = AccessTools.Method(typeof(DeathrattleSfxFixPlugin), "ShowMessagePrefix");
                _harmony.Patch(showMessageMethod, prefix: new HarmonyMethod(showMessagePrefix));
                patchedCount++;
            }

            if (rpcPlayerDiedMethod != null)
            {
                MethodInfo rpcPrefix = AccessTools.Method(typeof(DeathrattleSfxFixPlugin), "RpcPlayerDiedPrefix");
                MethodInfo rpcFinalizer = AccessTools.Method(typeof(DeathrattleSfxFixPlugin), "RpcPlayerDiedFinalizer");
                _harmony.Patch(
                    rpcPlayerDiedMethod,
                    prefix: new HarmonyMethod(rpcPrefix),
                    finalizer: new HarmonyMethod(rpcFinalizer));
                patchedCount++;
            }

            if (patchedCount > 0)
            {
                _log.LogInfo("Patched Deathrattle (" + patchedCount + " hook(s) installed).");
            }
            else
            {
                _log.LogWarning("Could not locate target Deathrattle methods; patches not applied.");
            }
        }

        private void OnDestroy()
        {
            if (_harmony != null)
            {
                _harmony.UnpatchSelf();
            }

            if (_deathBellClip != null)
            {
                if (_clipField != null)
                {
                    AudioClip currentClip = _clipField.GetValue(null) as AudioClip;
                    if (currentClip == _deathBellClip)
                    {
                        _clipField.SetValue(null, null);
                    }
                }

                if (_layerClipField != null)
                {
                    AudioClip currentLayer = _layerClipField.GetValue(null) as AudioClip;
                    if (currentLayer == _deathBellClip)
                    {
                        _layerClipField.SetValue(null, null);
                    }
                }

                UnityEngine.Object.Destroy(_deathBellClip);
                _deathBellClip = null;
            }
        }

        private static void PlayPrefix(object __instance)
        {
            try
            {
                EnsureDeathBellAudio();

                if (__instance == null || _sourceMethod == null)
                {
                    return;
                }

                AudioSource source = _sourceMethod.Invoke(__instance, null) as AudioSource;
                ApplySfxMixer(source);
            }
            catch (Exception ex)
            {
                if (_log != null)
                {
                    _log.LogError("Failed to route Deathrattle audio before Play: " + ex);
                }
            }
        }

        private static void SourcePostfix(AudioSource __result)
        {
            try
            {
                ApplySfxMixer(__result);
            }
            catch (Exception ex)
            {
                if (_log != null)
                {
                    _log.LogError("Failed to route Deathrattle audio in Source: " + ex);
                }
            }
        }

        private static bool BeamRoutinePrefix(ref IEnumerator __result)
        {
            __result = EmptyRoutine();
            return false;
        }

        private static IEnumerator EmptyRoutine()
        {
            yield break;
        }

        private static void RpcPlayerDiedPrefix()
        {
            _inRemoteDeathRpc = true;
        }

        private static void RpcPlayerDiedFinalizer()
        {
            _inRemoteDeathRpc = false;
        }

        private static bool ShowMessagePrefix()
        {
            return !_inRemoteDeathRpc;
        }

        private static void EnsureDeathBellAudio()
        {
            if (_clipField == null && _layerClipField == null)
            {
                return;
            }

            if (_deathBellClip == null)
            {
                _deathBellClip = LoadEmbeddedWav(DeathBellResourceName, "DeathrattleDeathBell");
                if (_deathBellClip == null)
                {
                    return;
                }
            }

            bool changed = false;

            if (_clipField != null)
            {
                AudioClip currentClip = _clipField.GetValue(null) as AudioClip;
                if (currentClip != _deathBellClip)
                {
                    if (currentClip != null)
                    {
                        UnityEngine.Object.Destroy(currentClip);
                    }

                    _clipField.SetValue(null, _deathBellClip);
                    changed = true;
                }
            }

            if (_layerClipField != null)
            {
                AudioClip currentLayer = _layerClipField.GetValue(null) as AudioClip;
                if (currentLayer != null)
                {
                    if (currentLayer != _deathBellClip)
                    {
                        UnityEngine.Object.Destroy(currentLayer);
                    }

                    _layerClipField.SetValue(null, null);
                    changed = true;
                }
            }

            if (changed && !_loggedAudioReplacement && _log != null)
            {
                _loggedAudioReplacement = true;
                _log.LogInfo("Replaced Deathrattle sounds with embedded death_bell.wav (disabled Wilhelm scream and teleport layer).");
            }
        }

        private static AudioClip LoadEmbeddedWav(string resourceName, string clipName)
        {
            try
            {
                Stream stream = typeof(DeathrattleSfxFixPlugin).Assembly.GetManifestResourceStream(resourceName);
                if (stream == null)
                {
                    if (_log != null)
                    {
                        _log.LogError("Embedded sound resource '" + resourceName + "' was not found.");
                    }
                    return null;
                }

                byte[] bytes;
                using (stream)
                using (MemoryStream ms = new MemoryStream())
                {
                    stream.CopyTo(ms);
                    bytes = ms.ToArray();
                }

                if (bytes.Length < 44 ||
                    Encoding.ASCII.GetString(bytes, 0, 4) != "RIFF" ||
                    Encoding.ASCII.GetString(bytes, 8, 4) != "WAVE")
                {
                    if (_log != null)
                    {
                        _log.LogError("Embedded sound '" + resourceName + "' is not a valid RIFF/WAVE file.");
                    }
                    return null;
                }

                int audioFormat = 0;
                int channels = 0;
                int sampleRate = 0;
                int bitsPerSample = 0;
                int dataOffset = -1;
                int dataSize = 0;

                int offset = 12;
                while (offset + 8 <= bytes.Length)
                {
                    string chunkId = Encoding.ASCII.GetString(bytes, offset, 4);
                    int chunkSize = BitConverter.ToInt32(bytes, offset + 4);
                    if (chunkSize < 0)
                    {
                        break;
                    }

                    if (chunkId == "fmt " && offset + 24 <= bytes.Length)
                    {
                        audioFormat = BitConverter.ToInt16(bytes, offset + 8);
                        channels = BitConverter.ToInt16(bytes, offset + 10);
                        sampleRate = BitConverter.ToInt32(bytes, offset + 12);
                        bitsPerSample = BitConverter.ToInt16(bytes, offset + 22);
                    }
                    else if (chunkId == "data")
                    {
                        dataOffset = offset + 8;
                        dataSize = Math.Min(chunkSize, bytes.Length - dataOffset);
                        break;
                    }

                    offset += 8 + chunkSize + (chunkSize & 1);
                }

                if (audioFormat != 1 || bitsPerSample != 16 || channels <= 0 || sampleRate <= 0 || dataOffset < 0 || dataSize <= 0)
                {
                    if (_log != null)
                    {
                        _log.LogError("Embedded sound '" + resourceName + "' is not a 16-bit PCM WAV.");
                    }
                    return null;
                }

                int sampleCount = dataSize / 2;
                float[] samples = new float[sampleCount];
                for (int i = 0; i < sampleCount; i++)
                {
                    samples[i] = BitConverter.ToInt16(bytes, dataOffset + i * 2) / 32768f;
                }

                AudioClip clip = AudioClip.Create(clipName, sampleCount / channels, channels, sampleRate, false);
                clip.SetData(samples, 0);
                return clip;
            }
            catch (Exception ex)
            {
                if (_log != null)
                {
                    _log.LogError("Failed to load embedded sound '" + resourceName + "': " + ex);
                }
                return null;
            }
        }

        private static void ApplySfxMixer(AudioSource source)
        {
            if (source == null || source.outputAudioMixerGroup != null)
            {
                return;
            }

            AudioMan audioMan = AudioMan.instance;
            if (audioMan == null)
            {
                return;
            }

            AudioMixerGroup group = audioMan.m_guiMixer;
            if (group == null && audioMan.m_masterMixer != null)
            {
                AudioMixerGroup[] groups = audioMan.m_masterMixer.FindMatchingGroups("SFX");
                if (groups != null && groups.Length > 0)
                {
                    group = groups[0];
                }
            }

            if (group != null)
            {
                source.outputAudioMixerGroup = group;
                if (!_loggedRouting && _log != null)
                {
                    _loggedRouting = true;
                    _log.LogInfo("Routed Deathrattle AudioSource to mixer group '" + group.name + "'.");
                }
            }
        }
    }
}
