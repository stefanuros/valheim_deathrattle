using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.UI;

namespace DeathrattleSfxFix
{
    [BepInPlugin(PluginGuid, PluginName, PluginVersion)]
    [BepInDependency("com.server.deathrattle")]
    public class DeathrattleSfxFixPlugin : BaseUnityPlugin
    {
        public const string PluginGuid = "com.stefanuros.deathrattle.sfxfix";
        public const string PluginName = "Deathrattle SFX Fix";
        public const string PluginVersion = "1.5.1";
        private const string DeathBellResourceName = "DeathrattleSfxFix.death_bell.wav";
        private const string ChatColor = "#FF7B72";

        private static ManualLogSource _log;
        private static MethodInfo _sourceMethod;
        private static FieldInfo _clipField;
        private static FieldInfo _layerClipField;
        private static FieldInfo _chatHideTimerField;
        private static AudioClip _deathBellClip;
        private static bool _loggedRouting;
        private static bool _loggedAudioReplacement;
        private static bool _inRemoteDeathRpc;
        private static ConfigEntry<bool> _chatNotificationsEnabled;
        private static ConfigEntry<bool> _gameNotificationsEnabled;
        private static ConfigEntry<float> _volumeSetting;
        private static float _volume = 1f;
        private static AudioSource _liveSource;
        private static UnityEngine.Object _injectedAudioTab;
        private static Slider _volumeSlider;
        private static TMP_Text _volumeValueText;
        private static bool _updatingVolumeSlider;
        private static bool _loggedSliderInjection;
        private static FieldInfo _pluginInstanceField;
        private static PropertyInfo _messagesEnabledProperty;
        private static bool _loggedYouDiedSuppression;
        private Harmony _harmony;

        private void Awake()
        {
            _log = Logger;
            _harmony = new Harmony(PluginGuid);

            _chatNotificationsEnabled = Config.Bind(
                "Notifications",
                "Chat",
                true,
                "Show death messages, including your own, in the chat window.");
            _gameNotificationsEnabled = Config.Bind(
                "Notifications",
                "GameNotification",
                true,
                "Show other players' death messages in the in-game notification area.");

            _volumeSetting = Config.Bind(
                "Audio",
                "Volume",
                1f,
                new ConfigDescription(
                    "Volume of the Deathrattle death bell, from 0 (silent) to 1 (full). Also available as a slider in the in-game Audio settings.",
                    new AcceptableValueRange<float>(0f, 1f)));
            _volume = Mathf.Clamp01(_volumeSetting.Value);
            _volumeSetting.SettingChanged += OnVolumeSettingChanged;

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
            MethodInfo onPlayerDiedMethod = AccessTools.Method(targetType, "OnPlayerDied");
            MethodInfo playerMessageMethod = AccessTools.Method(typeof(Player), "Message");
            MethodInfo messageHudShowMessageMethod = AccessTools.Method(typeof(MessageHud), "ShowMessage");

            Type rpcPatchType = AccessTools.TypeByName("Deathrattle.Game_Start_Patch");
            MethodInfo rpcPlayerDiedMethod = rpcPatchType != null
                ? AccessTools.Method(rpcPatchType, "RPC_PlayerDied")
                : null;

            Type audioSettingsType = AccessTools.TypeByName("Valheim.SettingsGui.AudioSettings");
            MethodInfo audioSettingsInitializeMethod = audioSettingsType != null
                ? AccessTools.Method(audioSettingsType, "Initialize")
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

            if (onPlayerDiedMethod != null)
            {
                MethodInfo onPlayerDiedPrefix = AccessTools.Method(typeof(DeathrattleSfxFixPlugin), "OnPlayerDiedPrefix");
                _harmony.Patch(onPlayerDiedMethod, prefix: new HarmonyMethod(onPlayerDiedPrefix));
                patchedCount++;
            }

            if (playerMessageMethod != null)
            {
                MethodInfo playerMessagePrefix = AccessTools.Method(typeof(DeathrattleSfxFixPlugin), "PlayerMessagePrefix");
                _harmony.Patch(playerMessageMethod, prefix: new HarmonyMethod(playerMessagePrefix));
                patchedCount++;
            }

            if (messageHudShowMessageMethod != null)
            {
                MethodInfo messageHudPrefix = AccessTools.Method(typeof(DeathrattleSfxFixPlugin), "MessageHudShowMessagePrefix");
                _harmony.Patch(messageHudShowMessageMethod, prefix: new HarmonyMethod(messageHudPrefix));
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

            if (audioSettingsInitializeMethod != null)
            {
                MethodInfo audioSettingsPostfix = AccessTools.Method(typeof(DeathrattleSfxFixPlugin), "AudioSettingsInitializePostfix");
                _harmony.Patch(audioSettingsInitializeMethod, postfix: new HarmonyMethod(audioSettingsPostfix));
                patchedCount++;
            }
            else if (_log != null)
            {
                _log.LogWarning("Valheim.SettingsGui.AudioSettings was not found; the Death Bell volume slider will not be added.");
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

            if (_volumeSetting != null)
            {
                _volumeSetting.SettingChanged -= OnVolumeSettingChanged;
            }

            _injectedAudioTab = null;
            _volumeSlider = null;
            _volumeValueText = null;
            _liveSource = null;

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

                if (source != null)
                {
                    source.volume = _volume;
                    _liveSource = source;
                }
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

        // Valheim's own "YOU DIED!" center message is shown alongside Deathrattle's
        // custom center message. Skip it while Deathrattle is showing its own.
        // Both the direct Player.Message path and the RPC_Message path end up at
        // MessageHud.ShowMessage, so guard earlier where possible and at the HUD too.
        private static bool PlayerMessagePrefix(MessageHud.MessageType type, string msg)
        {
            return !ShouldSuppressYouDied(type, msg);
        }

        private static bool MessageHudShowMessagePrefix(MessageHud.MessageType type, string text)
        {
            return !ShouldSuppressYouDied(type, text);
        }

        private static bool ShouldSuppressYouDied(MessageHud.MessageType type, string text)
        {
            if (type != MessageHud.MessageType.Center || text != "$msg_youdied")
            {
                return false;
            }

            if (!DeathrattleMessageEnabled())
            {
                return false;
            }

            if (!_loggedYouDiedSuppression && _log != null)
            {
                _loggedYouDiedSuppression = true;
                _log.LogInfo("Suppressed Valheim's built-in 'YOU DIED!' center message while Deathrattle shows its own.");
            }

            return true;
        }

        private static bool DeathrattleMessageEnabled()
        {
            try
            {
                Type targetType = AccessTools.TypeByName("Deathrattle.DeathrattlePlugin");
                if (targetType == null)
                {
                    return false;
                }

                if (_pluginInstanceField == null)
                {
                    _pluginInstanceField = AccessTools.Field(targetType, "Instance");
                }

                object plugin = _pluginInstanceField != null ? _pluginInstanceField.GetValue(null) : null;
                if (plugin == null)
                {
                    return false;
                }

                if (_messagesEnabledProperty == null)
                {
                    _messagesEnabledProperty = AccessTools.Property(targetType, "MessagesEnabled");
                }

                if (_messagesEnabledProperty != null)
                {
                    object enabled = _messagesEnabledProperty.GetValue(plugin, null);
                    return enabled is bool && (bool)enabled;
                }

                // Fallback for a renamed property: read the ShowMessage config entry
                // directly (ConfigEntry<bool>._showMessage).
                FieldInfo showMessageField = AccessTools.Field(targetType, "_showMessage");
                object entry = showMessageField != null ? showMessageField.GetValue(plugin) : null;
                if (entry == null)
                {
                    return false;
                }

                PropertyInfo valueProperty = entry.GetType().GetProperty("Value");
                object value = valueProperty != null ? valueProperty.GetValue(entry, null) : null;
                return value is bool && (bool)value;
            }
            catch
            {
                return false;
            }
        }

        private static void OnPlayerDiedPrefix(string message)
        {
            if (string.IsNullOrEmpty(message))
            {
                return;
            }

            try
            {
                string safeMessage = SanitizeMessage(message);

                if (_chatNotificationsEnabled != null && _chatNotificationsEnabled.Value)
                {
                    ShowInChat(safeMessage);
                }

                // Observers also get the top-left notification; the dying player already
                // sees Deathrattle's center-screen message.
                if (_inRemoteDeathRpc && _gameNotificationsEnabled != null && _gameNotificationsEnabled.Value)
                {
                    ShowInNotification(safeMessage);
                }
            }
            catch (Exception ex)
            {
                if (_log != null)
                {
                    _log.LogError("Failed to show death message: " + ex);
                }
            }
        }

        private static string SanitizeMessage(string message)
        {
            return message.Replace('<', ' ').Replace('>', ' ');
        }

        private static void ShowInChat(string message)
        {
            Chat chat = Chat.instance;
            if (chat == null)
            {
                return;
            }

            chat.AddString("<color=" + ChatColor + ">" + message + "</color>");

            // Match the game's own chat behaviour so the window pops open for the message.
            if (_chatHideTimerField == null)
            {
                _chatHideTimerField = AccessTools.Field(typeof(Chat), "m_hideTimer");
            }

            if (_chatHideTimerField != null)
            {
                _chatHideTimerField.SetValue(chat, 0f);
            }
        }

        private static void ShowInNotification(string message)
        {
            MessageHud hud = MessageHud.instance;
            if (hud == null)
            {
                return;
            }

            hud.ShowMessage(MessageHud.MessageType.TopLeft, message, 0, null, false, true);
        }

        private static void OnVolumeSettingChanged(object sender, EventArgs e)
        {
            _volume = Mathf.Clamp01(_volumeSetting != null ? _volumeSetting.Value : 1f);

            if (_volumeSlider != null)
            {
                _updatingVolumeSlider = true;
                _volumeSlider.value = _volume;
                _updatingVolumeSlider = false;
            }

            UpdateVolumeText();
            ApplyVolume();
        }

        private static void OnVolumeSliderChanged(float value)
        {
            if (_updatingVolumeSlider)
            {
                return;
            }

            _volume = Mathf.Clamp01(value);

            if (_volumeSetting != null && Mathf.Abs(_volumeSetting.Value - _volume) > 0.0001f)
            {
                _volumeSetting.Value = _volume;
            }

            UpdateVolumeText();
            ApplyVolume();
        }

        private static void UpdateVolumeText()
        {
            if (_volumeValueText != null)
            {
                _volumeValueText.text = Mathf.RoundToInt(_volume * 100f) + "%";
            }
        }

        private static void ApplyVolume()
        {
            if (_liveSource != null)
            {
                _liveSource.volume = _volume;
            }
        }

        private static void AudioSettingsInitializePostfix(object __instance)
        {
            try
            {
                UnityEngine.Object instanceObject = __instance as UnityEngine.Object;
                if (instanceObject == null)
                {
                    return;
                }

                if (_injectedAudioTab == instanceObject && _volumeSlider != null)
                {
                    return;
                }

                Type type = __instance.GetType();
                Slider sfxSlider = AccessTools.Field(type, "m_sfxVolumeSlider")?.GetValue(__instance) as Slider;
                if (sfxSlider == null)
                {
                    LogSliderWarning("Could not find the Effects volume slider; Death Bell slider was not added.");
                    return;
                }

                Slider musicSlider = AccessTools.Field(type, "m_musicVolumeSlider")?.GetValue(__instance) as Slider;
                Slider masterSlider = AccessTools.Field(type, "m_volumeSlider")?.GetValue(__instance) as Slider;
                Transform otherSlider = musicSlider != null
                    ? musicSlider.transform
                    : (masterSlider != null ? masterSlider.transform : null);

                Transform content = FindCommonAncestor(sfxSlider.transform, otherSlider);
                if (content == null)
                {
                    Transform current = sfxSlider.transform;
                    while (current.parent != null && current.parent.GetComponent<LayoutGroup>() == null)
                    {
                        current = current.parent;
                    }

                    content = current.parent;
                }

                if (content == null)
                {
                    LogSliderWarning("Could not find the Audio settings row container; Death Bell slider was not added.");
                    return;
                }

                Transform row = FindSliderRow(content, sfxSlider);
                GameObject rowClone = UnityEngine.Object.Instantiate(row.gameObject, content, false);
                rowClone.name = "DeathBellVolumeRow";
                rowClone.transform.SetSiblingIndex(row.GetSiblingIndex() + 1);
                rowClone.SetActive(true);

                Slider cloneSlider = rowClone.GetComponentInChildren<Slider>(true);
                if (cloneSlider == null)
                {
                    UnityEngine.Object.Destroy(rowClone);
                    LogSliderWarning("Cloned Audio settings row had no Slider; Death Bell slider was not added.");
                    return;
                }

                TMP_Text sfxValueText = AccessTools.Field(type, "m_sfxVolumeText")?.GetValue(__instance) as TMP_Text;
                TMP_Text[] texts = rowClone.GetComponentsInChildren<TMP_Text>(true);
                TMP_Text valueText = FindCloneOf(row, rowClone, sfxValueText);
                TMP_Text labelText = null;

                if (texts.Length > 0)
                {
                    Array.Sort(texts, CompareTextsByPosition);
                    if (valueText == null)
                    {
                        valueText = texts.Length > 1 ? texts[texts.Length - 1] : null;
                    }

                    for (int i = 0; i < texts.Length; i++)
                    {
                        if (texts[i] != valueText)
                        {
                            labelText = texts[i];
                            break;
                        }
                    }
                }

                if (labelText != null)
                {
                    labelText.text = "Death Bell";
                }

                // Drop the Effects slider's serialized callback and tooltip from the clone.
                cloneSlider.onValueChanged = new Slider.SliderEvent();
                RemoveSettingsTooltips(rowClone);

                cloneSlider.minValue = 0f;
                cloneSlider.maxValue = 1f;
                cloneSlider.wholeNumbers = false;
                _updatingVolumeSlider = true;
                cloneSlider.value = _volume;
                _updatingVolumeSlider = false;
                cloneSlider.onValueChanged.AddListener(OnVolumeSliderChanged);

                _injectedAudioTab = instanceObject;
                _volumeSlider = cloneSlider;
                _volumeValueText = valueText;
                UpdateVolumeText();

                if (!_loggedSliderInjection && _log != null)
                {
                    _loggedSliderInjection = true;
                    _log.LogInfo("Added the Death Bell volume slider to Valheim's Audio settings.");
                }
            }
            catch (Exception ex)
            {
                if (_log != null)
                {
                    _log.LogError("Failed to add the Death Bell volume slider: " + ex);
                }
            }
        }

        private static Transform FindCommonAncestor(Transform a, Transform b)
        {
            if (a == null || b == null)
            {
                return null;
            }

            HashSet<Transform> ancestors = new HashSet<Transform>();
            for (Transform current = a; current != null; current = current.parent)
            {
                ancestors.Add(current);
            }

            for (Transform current = b; current != null; current = current.parent)
            {
                if (ancestors.Contains(current))
                {
                    return current;
                }
            }

            return null;
        }

        private static Transform FindSliderRow(Transform content, Slider slider)
        {
            Transform best = slider.transform;
            Transform current = slider.transform;

            while (current.parent != null && current.parent != content)
            {
                current = current.parent;
                if (current.GetComponentsInChildren<Slider>(true).Length != 1)
                {
                    break;
                }

                best = current;
            }

            return best;
        }

        private static TMP_Text FindCloneOf(Transform sourceRow, GameObject rowClone, Component sourceComponent)
        {
            if (sourceComponent == null || sourceRow == null || rowClone == null)
            {
                return null;
            }

            List<int> path = new List<int>();
            Transform current = sourceComponent.transform;
            while (current != null && current != sourceRow)
            {
                path.Add(current.GetSiblingIndex());
                current = current.parent;
            }

            if (current != sourceRow)
            {
                return null;
            }

            Transform cloneTransform = rowClone.transform;
            for (int i = path.Count - 1; i >= 0; i--)
            {
                int index = path[i];
                if (index < 0 || index >= cloneTransform.childCount)
                {
                    return null;
                }

                cloneTransform = cloneTransform.GetChild(index);
            }

            return cloneTransform.GetComponent<TMP_Text>();
        }

        private static int CompareTextsByPosition(TMP_Text a, TMP_Text b)
        {
            int result = a.transform.position.x.CompareTo(b.transform.position.x);
            if (result != 0)
            {
                return result;
            }

            return a.transform.GetSiblingIndex().CompareTo(b.transform.GetSiblingIndex());
        }

        private static void RemoveSettingsTooltips(GameObject root)
        {
            MonoBehaviour[] behaviours = root.GetComponentsInChildren<MonoBehaviour>(true);
            for (int i = 0; i < behaviours.Length; i++)
            {
                if (behaviours[i] != null && behaviours[i].GetType().Name == "SettingsTooltip")
                {
                    UnityEngine.Object.Destroy(behaviours[i]);
                }
            }
        }

        private static void LogSliderWarning(string message)
        {
            if (_log != null)
            {
                _log.LogWarning(message);
            }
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
