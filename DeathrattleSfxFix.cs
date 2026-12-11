using System;
using System.Reflection;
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
        public const string PluginVersion = "1.0.0";

        private static ManualLogSource _log;
        private static MethodInfo _sourceMethod;
        private static bool _loggedRouting;
        private Harmony _harmony;

        private void Awake()
        {
            _log = Logger;
            _harmony = new Harmony(PluginGuid);

            Type targetType = AccessTools.TypeByName("Deathrattle.DeathrattlePlugin");
            if (targetType == null)
            {
                _log.LogWarning("Deathrattle.DeathrattlePlugin was not found; SFX volume patch not applied.");
                return;
            }

            _sourceMethod = AccessTools.Method(targetType, "Source");
            MethodInfo playMethod = AccessTools.Method(targetType, "Play");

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

            if (patchedCount > 0)
            {
                _log.LogInfo("Patched Deathrattle audio routing (" + patchedCount + " hook(s) installed).");
            }
            else
            {
                _log.LogWarning("Could not locate Deathrattle.DeathrattlePlugin.Play or Source; SFX volume patch not applied.");
            }
        }

        private void OnDestroy()
        {
            if (_harmony != null)
            {
                _harmony.UnpatchSelf();
            }
        }

        private static void PlayPrefix(object __instance)
        {
            try
            {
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
