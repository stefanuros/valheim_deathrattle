using System;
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

namespace ForWhomTheBellTolls
{
    [BepInPlugin(PluginGuid, PluginName, PluginVersion)]
    public class ForWhomTheBellTollsPlugin : BaseUnityPlugin
    {
        public const string PluginGuid = "com.stefanuros.forwhomthebelltolls";
        public const string PluginName = "For Whom the Bell Tolls";
        public const string PluginVersion = "1.0.0";

        internal const string RpcName = "ForWhomTheBellTolls_PlayerDied";

        private const string BellResourceName = "ForWhomTheBellTolls.death_bell.wav";
        private const string ChatColor = "#FF7B72";
        private const string CreatureMessagesFileName = "creature_messages.txt";

        private const int CauseHasAttacker = 1;
        private const int CauseAttackerIsPlayer = 2;
        private const int CauseAttackerIsBoss = 4;

        private const int MaxPlayerNameLength = 64;
        private const int MaxHitTypeLength = 64;
        private const int MaxPrefabNameLength = 128;
        private const int MaxDisplayNameLength = 128;

        // Defaults for creature-specific messages. They can be overridden by
        // placing a creature_messages.txt file next to the plugin DLL.
        private const string DefaultCreatureMessages = @"# For Whom the Bell Tolls: creature-specific death messages
# Format:  PrefabName = message
# {0} = dead player's name, {1} = creature's in-game name
# Creatures not listed here use KilledByCreature / KilledByBoss from the .cfg file.
# The game log (BepInEx\LogOutput.log) prints the prefab name of whatever killed
# you, so you can add any creature that's missing.

# ---- Bosses ----
Eikthyr = {0} was gored by Eikthyr
gd_king = {0} was crushed by The Elder
Bonemass = {0} was smothered by Bonemass
Dragon = {0} was frozen solid by Moder
GoblinKing = {0} was obliterated by Yagluth
SeekerQueen = {0} was devoured by The Queen
Fader = {0} was erased by Fader

# ---- Meadows ----
Boar = {0} was gored by a Boar
Neck = {0} was nibbled to death by a Neck
Deer = {0} was trampled by a Deer

# ---- Black Forest ----
Greyling = {0} was swarmed by a Greyling
Greydwarf = {0} was pelted to death by a Greydwarf
Greydwarf_Elite = {0} was clobbered by a Greydwarf Brute
Greydwarf_Shaman = {0} was cursed by a Greydwarf Shaman
Troll = {0} was smashed by a Troll
Skeleton = {0} was cut down by a Skeleton
Skeleton_Poison = {0} was poisoned by a Rancid Remains
Ghost = {0} was haunted to death by a Ghost

# ---- Swamp ----
Draugr = {0} was hacked apart by a Draugr
Draugr_Elite = {0} was cleaved by a Draugr Elite
Draugr_Ranged = {0} was shot down by a Draugr archer
Blob = {0} was dissolved by a Blob
BlobElite = {0} was dissolved by an Oozer
Leech = {0} was drained by a Leech
Wraith = {0} was claimed by a Wraith
Abomination = {0} was flattened by an Abomination
Surtling = {0} was set ablaze by a Surtling

# ---- Mountains ----
Wolf = {0} was mauled by a Wolf
Hatchling = {0} was frozen by a Drake
Fenring = {0} was torn to shreds by a Fenring. To shreds you say?
Fenring_Cultist = {0} was burned by a Cultist
Ulv = {0} was savaged by an Ulv
Bat = {0} was nibbled to death by a Bat
StoneGolem = {0} was pulverized by a Stone Golem

# ---- Plains ----
Lox = {0} was stomped by a Lox
Deathsquito = {0} was skewered by a Deathsquito
Goblin = {0} was butchered by a Fuling
GoblinArcher = {0} was shot down by a Fuling archer
GoblinBrute = {0} was crushed by a Fuling Berserker
GoblinShaman = {0} was hexed by a Fuling Shaman

# ---- Ocean ----
Serpent = {0} was swallowed by a Sea Serpent

# ---- Mistlands ----
Seeker = {0} was impaled by a Seeker
SeekerBrute = {0} was crushed by a Seeker Soldier
SeekerBrood = {0} was overrun by Seeker Brood
Tick = {0} was drained dry by a Tick
Gjall = {0} was bombarded by a Gjall
Dverger = {0} was cut down by a Dvergr
DvergerMage = {0} was blasted by a Dvergr Mage
Hare = {0} was somehow killed by a Hare

# ---- Ashlands ----
Charred_Melee = {0} was cut down by a Charred Warrior
Charred_Archer = {0} was shot down by a Charred Marksman
Charred_Mage = {0} was incinerated by a Charred Warlock
Charred_Twitcher = {0} was shredded by a Charred Twitcher
Morgen = {0} was mauled by a Morgen
FallenValkyrie = {0} was struck down by a Fallen Valkyrie
Asksvin = {0} was trampled by an Asksvin
Volture = {0} was picked apart by a Volture
BonemawSerpent = {0} was devoured by a Bonemaw Serpent
";

        private static readonly string[][] DefaultTypeMessages = new string[][]
        {
            new string[] { "Fall", "{0} broke their legs falling" },
            new string[] { "Drowning", "{0} drowned" },
            new string[] { "Burning", "{0} burned to death" },
            new string[] { "Freezing", "{0} froze to death" },
            new string[] { "Poisoned", "{0} succumbed to poison" },
            new string[] { "Water", "{0} was claimed by the water" },
            new string[] { "Smoke", "{0} choked on smoke" },
            new string[] { "EdgeOfWorld", "{0} fell off the edge of the world" },
            new string[] { "Impact", "{0} was crushed by a heavy impact" },
            new string[] { "Cart", "{0} was run over by a cart" },
            new string[] { "Tree", "{0} was crushed by a falling tree" },
            new string[] { "Self", "{0} was undone by their own doing" },
            new string[] { "Structural", "{0} was crushed by a collapsing structure" },
            new string[] { "Turret", "{0} was shot by a turret" },
            new string[] { "Boat", "{0} was struck by a boat" },
            new string[] { "Stalagtite", "{0} was impaled by a falling stalactite" },
            new string[] { "Catapult", "{0} was struck by a catapult" },
            new string[] { "CinderFire", "{0} was scorched by cinder fire" },
            new string[] { "AshlandsOcean", "{0} was boiled alive in the Ashlands sea" },
            new string[] { "AshlandsLava", "{0} melted in Ashlands lava" },
            new string[] { "Incinerator", "{0} was incinerated" },
            new string[] { "DrawBridge", "{0} was crushed by a drawbridge" }
        };

        internal static ForWhomTheBellTollsPlugin Instance;
        internal static ManualLogSource Log;

        internal static float LocalDeathTime = -100f;
        internal static string PendingLocalMessage;
        internal static float PendingLocalTime = -100f;
        internal static HitData LastLocalHit;

        private ConfigEntry<bool> _showMessage;
        private ConfigEntry<bool> _showCause;
        private ConfigEntry<bool> _chatNotifications;
        private ConfigEntry<bool> _gameNotifications;
        private ConfigEntry<string> _unknownMessage;
        private ConfigEntry<string> _creatureMessage;
        private ConfigEntry<string> _bossMessage;
        private ConfigEntry<string> _playerMessage;

        private readonly Dictionary<string, ConfigEntry<string>> _typeMessages =
            new Dictionary<string, ConfigEntry<string>>();
        private readonly Dictionary<string, string> _creatureMessages =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        private static ConfigEntry<float> _volumeSetting;
        private static float _volume = 1f;
        private static AudioClip _bellClip;
        private static AudioSource _source;
        private static AudioSource _liveSource;
        private static bool _loggedRouting;
        private static bool _loggedYouDiedSuppression;

        private static UnityEngine.Object _injectedAudioTab;
        private static Slider _volumeSlider;
        private static TMP_Text _volumeValueText;
        private static bool _updatingVolumeSlider;
        private static bool _loggedSliderInjection;
        private static float _volumeBeforeSettings = 1f;

        private static FieldInfo _chatHideTimerField;
        private static FieldInfo _lastHitField;

        private Harmony _harmony;

        // Everything needed to describe a death. The dying client sends this
        // over the network so each client can format the message with its own
        // Messages config.
        private struct DeathCause
        {
            public string PlayerName;
            public string HitType;
            public string AttackerPrefab;
            public string AttackerName;
            public bool HasAttacker;
            public bool AttackerIsPlayer;
            public bool AttackerIsBoss;
        }

        internal static bool IsHeadless
        {
            get { return ZNet.instance != null && ZNet.instance.IsDedicated(); }
        }

        private void Awake()
        {
            Instance = this;
            Log = Logger;

            _chatNotifications = Config.Bind(
                "Notifications",
                "Chat",
                true,
                "Show death messages, including your own, in the chat window.");
            _gameNotifications = Config.Bind(
                "Notifications",
                "GameNotification",
                true,
                "Show other players' death messages in the top-left notification area.");

            _showMessage = Config.Bind(
                "Messages",
                "ShowMessage",
                true,
                "Show a message in the center of the screen when you die.");
            _showCause = Config.Bind(
                "Messages",
                "ShowCauseOfDeath",
                true,
                "Use cause-of-death messages. If false, always uses UnknownCause.");

            _volumeSetting = Config.Bind(
                "Audio",
                "Volume",
                1f,
                new ConfigDescription(
                    "Volume of the death bell, from 0 (silent) to 1 (full). Also available as a slider in the in-game Audio settings.",
                    new AcceptableValueRange<float>(0f, 1f)));
            _volume = Mathf.Clamp01(_volumeSetting.Value);
            _volumeBeforeSettings = _volume;
            _volumeSetting.SettingChanged += OnVolumeSettingChanged;

            _unknownMessage = Config.Bind(
                "Messages",
                "UnknownCause",
                "{0} had fallen",
                "Used when the cause can't be determined. {0} = player name.");
            _creatureMessage = Config.Bind(
                "Messages",
                "KilledByCreature",
                "{0} was slain by a {1}",
                "Killed by a creature. {0} = player name, {1} = creature name.");
            _bossMessage = Config.Bind(
                "Messages",
                "KilledByBoss",
                "{0} was slain by {1}",
                "Killed by a boss. {0} = player name, {1} = boss name.");
            _playerMessage = Config.Bind(
                "Messages",
                "KilledByPlayer",
                "{0} was slain by {1}",
                "Killed by another player. {0} = player name, {1} = killer's name.");

            foreach (string[] entry in DefaultTypeMessages)
            {
                _typeMessages[entry[0]] = Config.Bind(
                    "Messages",
                    entry[0],
                    entry[1],
                    "Death by " + entry[0] + ". {0} = player name.");
            }

            _chatHideTimerField = AccessTools.Field(typeof(Chat), "m_hideTimer");

            LoadCreatureMessages();

            _bellClip = LoadEmbeddedWav(BellResourceName, "ForWhomTheBellTollsBell");
            if (_bellClip == null && Log != null)
            {
                Log.LogError("The embedded death bell sound could not be loaded.");
            }

            _harmony = new Harmony(PluginGuid);
            ApplyPatches();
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

            if (_source != null)
            {
                UnityEngine.Object.Destroy(_source.gameObject);
                _source = null;
            }

            if (_bellClip != null)
            {
                UnityEngine.Object.Destroy(_bellClip);
                _bellClip = null;
            }
        }

        private void Update()
        {
            // Drop a stale pending local death so it can't suppress an
            // unrelated center message much later.
            if (PendingLocalMessage != null && Time.time - PendingLocalTime > 10f)
            {
                PendingLocalMessage = null;
            }
        }

        private void ApplyPatches()
        {
            int patchedCount = 0;

            _lastHitField = AccessTools.Field(typeof(Character), "m_lastHit");
            if (_lastHitField == null && Log != null)
            {
                Log.LogWarning("Character.m_lastHit was not found; death causes may fall back to UnknownCause.");
            }

            MethodInfo gameStartMethod = AccessTools.Method(typeof(Game), "Start");
            if (gameStartMethod != null)
            {
                MethodInfo postfix = AccessTools.Method(
                    typeof(ForWhomTheBellTollsPlugin), "GameStartPostfix");
                _harmony.Patch(gameStartMethod, postfix: new HarmonyMethod(postfix));
                patchedCount++;
            }

            MethodInfo playerOnDeathMethod = AccessTools.Method(typeof(Player), "OnDeath");
            if (playerOnDeathMethod != null)
            {
                MethodInfo prefix = AccessTools.Method(
                    typeof(ForWhomTheBellTollsPlugin), "PlayerOnDeathPrefix");
                _harmony.Patch(playerOnDeathMethod, prefix: new HarmonyMethod(prefix));
                patchedCount++;
            }

            MethodInfo characterDamageMethod = AccessTools.Method(typeof(Character), "RPC_Damage");
            if (characterDamageMethod != null)
            {
                MethodInfo prefix = AccessTools.Method(
                    typeof(ForWhomTheBellTollsPlugin), "CharacterRpcDamagePrefix");
                _harmony.Patch(characterDamageMethod, prefix: new HarmonyMethod(prefix));
                patchedCount++;
            }

            MethodInfo messageHudMethod = AccessTools.Method(typeof(MessageHud), "ShowMessage");
            if (messageHudMethod != null)
            {
                MethodInfo prefix = AccessTools.Method(
                    typeof(ForWhomTheBellTollsPlugin), "MessageHudShowMessagePrefix");
                _harmony.Patch(messageHudMethod, prefix: new HarmonyMethod(prefix));
                patchedCount++;
            }

            Type audioSettingsType = AccessTools.TypeByName("Valheim.SettingsGui.AudioSettings");
            MethodInfo audioSettingsInitializeMethod = audioSettingsType != null
                ? AccessTools.Method(audioSettingsType, "Initialize")
                : null;
            if (audioSettingsInitializeMethod != null)
            {
                MethodInfo postfix = AccessTools.Method(
                    typeof(ForWhomTheBellTollsPlugin), "AudioSettingsInitializePostfix");
                _harmony.Patch(audioSettingsInitializeMethod, postfix: new HarmonyMethod(postfix));
                patchedCount++;
            }
            else if (Log != null)
            {
                Log.LogWarning("Valheim.SettingsGui.AudioSettings was not found; the Death Bell volume slider will not be added.");
            }

            MethodInfo audioSettingsBackMethod = audioSettingsType != null
                ? AccessTools.Method(audioSettingsType, "OnBack")
                : null;
            if (audioSettingsBackMethod != null)
            {
                MethodInfo postfix = AccessTools.Method(
                    typeof(ForWhomTheBellTollsPlugin), "AudioSettingsOnBackPostfix");
                _harmony.Patch(audioSettingsBackMethod, postfix: new HarmonyMethod(postfix));
                patchedCount++;
            }

            if (patchedCount > 0)
            {
                Log.LogInfo("Patched " + patchedCount + " game hook(s).");
            }
            else
            {
                Log.LogWarning("Could not locate any target methods; patches were not applied.");
            }
        }

        private static void GameStartPostfix()
        {
            try
            {
                if (ZRoutedRpc.instance == null)
                {
                    if (Log != null)
                    {
                        Log.LogError("ZRoutedRpc was not ready; the death notification RPC was not registered.");
                    }
                    return;
                }

                ZRoutedRpc.instance.Register<string, string, string, string, int>(
                    RpcName,
                    (RoutedMethod<string, string, string, string, int>.Method)RpcPlayerDied);
            }
            catch (Exception ex)
            {
                if (Log != null)
                {
                    Log.LogError("Couldn't register the death notification RPC: " + ex.Message);
                }
            }
        }

        private static void RpcPlayerDied(
            long sender,
            string playerName,
            string hitType,
            string attackerPrefab,
            string attackerName,
            int flags)
        {
            try
            {
                if (Instance == null || ZNet.instance == null)
                {
                    return;
                }

                if (sender == ZNet.GetUID())
                {
                    return;
                }

                if (!IsValidDeathPayload(playerName, hitType, attackerPrefab, attackerName))
                {
                    if (Log != null)
                    {
                        Log.LogWarning("Ignored a malformed death notice.");
                    }
                    return;
                }

                Player localPlayer = Player.m_localPlayer;
                if (localPlayer != null &&
                    localPlayer.GetPlayerName() == playerName &&
                    Time.time - LocalDeathTime < 2f)
                {
                    return;
                }

                DeathCause cause = new DeathCause
                {
                    PlayerName = playerName,
                    HitType = hitType ?? string.Empty,
                    AttackerPrefab = attackerPrefab ?? string.Empty,
                    AttackerName = attackerName ?? string.Empty,
                    HasAttacker = (flags & CauseHasAttacker) != 0,
                    AttackerIsPlayer = (flags & CauseAttackerIsPlayer) != 0,
                    AttackerIsBoss = (flags & CauseAttackerIsBoss) != 0
                };

                if (cause.HasAttacker && string.IsNullOrEmpty(cause.AttackerName))
                {
                    cause.HasAttacker = false;
                    cause.AttackerIsPlayer = false;
                    cause.AttackerIsBoss = false;
                }

                Instance.OnRemotePlayerDied(cause);
            }
            catch (Exception ex)
            {
                if (Log != null)
                {
                    Log.LogError("Death notice failed: " + ex);
                }
            }
        }

        private static bool IsValidDeathPayload(
            string playerName,
            string hitType,
            string attackerPrefab,
            string attackerName)
        {
            return !string.IsNullOrEmpty(playerName) &&
                   playerName.Length <= MaxPlayerNameLength &&
                   (hitType == null || hitType.Length <= MaxHitTypeLength) &&
                   (attackerPrefab == null || attackerPrefab.Length <= MaxPrefabNameLength) &&
                   (attackerName == null || attackerName.Length <= MaxDisplayNameLength);
        }

        private static void PlayerOnDeathPrefix(Player __instance)
        {
            try
            {
                if (__instance == null || (UnityEngine.Object)__instance != (UnityEngine.Object)Player.m_localPlayer)
                {
                    return;
                }

                RunLocalDeath(__instance);
            }
            catch (Exception ex)
            {
                if (Log != null)
                {
                    Log.LogError("Death effect failed: " + ex);
                }
            }
        }

        private static void RunLocalDeath(Player player)
        {
            DeathCause cause = Instance.BuildDeathCause(player);
            string message = Instance.FormatDeathMessage(cause);
            LastLocalHit = null;
            LocalDeathTime = Time.time;

            bool headless = IsHeadless;
            if (!headless)
            {
                if (Instance._showMessage.Value)
                {
                    PendingLocalMessage = message;
                    PendingLocalTime = Time.time;
                }

                Instance.PlayBell();

                if (Instance._showMessage.Value)
                {
                    ShowCenter(message);
                }

                if (Instance._chatNotifications.Value)
                {
                    ShowInChat(message);
                }
            }

            if (ZRoutedRpc.instance != null)
            {
                ZRoutedRpc.instance.InvokeRoutedRPC(
                    0L,
                    RpcName,
                    new object[]
                    {
                        cause.PlayerName,
                        cause.HitType ?? string.Empty,
                        cause.AttackerPrefab ?? string.Empty,
                        cause.AttackerName ?? string.Empty,
                        GetCauseFlags(cause)
                    });
            }
        }

        private static int GetCauseFlags(DeathCause cause)
        {
            int flags = 0;
            if (cause.HasAttacker)
            {
                flags |= CauseHasAttacker;
            }
            if (cause.AttackerIsPlayer)
            {
                flags |= CauseAttackerIsPlayer;
            }
            if (cause.AttackerIsBoss)
            {
                flags |= CauseAttackerIsBoss;
            }
            return flags;
        }

        private void OnRemotePlayerDied(DeathCause cause)
        {
            if (IsHeadless)
            {
                return;
            }

            PlayBell();

            string message = FormatDeathMessage(cause);

            if (_chatNotifications.Value)
            {
                ShowInChat(message);
            }

            if (_gameNotifications.Value)
            {
                ShowInNotification(message);
            }
        }

        private DeathCause BuildDeathCause(Player player)
        {
            DeathCause cause = new DeathCause
            {
                PlayerName = player.GetPlayerName(),
                HitType = string.Empty,
                AttackerPrefab = string.Empty,
                AttackerName = string.Empty
            };

            HitData killingHit = GetKillingHit(player);
            if (killingHit == null)
            {
                return cause;
            }

            cause.HitType = killingHit.m_hitType.ToString();

            Character attacker = null;
            try
            {
                attacker = killingHit.GetAttacker();
            }
            catch
            {
            }

            if (attacker == null ||
                (UnityEngine.Object)attacker == (UnityEngine.Object)player ||
                !IsDirectKiller(cause.HitType))
            {
                return cause;
            }

            cause.HasAttacker = true;
            cause.AttackerPrefab = GetPrefabName(attacker);

            Player playerKiller = attacker as Player;
            if (playerKiller != null)
            {
                cause.AttackerIsPlayer = true;
                cause.AttackerName = playerKiller.GetPlayerName();
                return cause;
            }

            cause.AttackerIsBoss = attacker.IsBoss();
            cause.AttackerName = attacker.GetHoverName();

            if (Log != null)
            {
                Log.LogInfo(
                    "Killed by creature prefab '" + cause.AttackerPrefab +
                    "' (" + cause.AttackerName + ").");
            }

            return cause;
        }

        private static bool IsDirectKiller(string hitTypeName)
        {
            return string.IsNullOrEmpty(hitTypeName) ||
                   hitTypeName == "EnemyHit" ||
                   hitTypeName == "PlayerHit" ||
                   hitTypeName == "Undefined";
        }

        private string FormatDeathMessage(DeathCause cause)
        {
            string playerName = cause.PlayerName ?? string.Empty;

            if (!_showCause.Value || string.IsNullOrEmpty(cause.HitType))
            {
                return SafeFormat(_unknownMessage.Value, playerName, string.Empty);
            }

            if (cause.HasAttacker)
            {
                if (cause.AttackerIsPlayer)
                {
                    return SafeFormat(
                        _playerMessage.Value,
                        playerName,
                        cause.AttackerName ?? string.Empty);
                }

                string creatureTemplate = FindCreatureMessage(cause.AttackerPrefab);
                if (creatureTemplate != null)
                {
                    return SafeFormat(
                        creatureTemplate,
                        playerName,
                        cause.AttackerName ?? string.Empty);
                }

                return cause.AttackerIsBoss
                    ? SafeFormat(_bossMessage.Value, playerName, cause.AttackerName ?? string.Empty)
                    : SafeFormat(_creatureMessage.Value, playerName, cause.AttackerName ?? string.Empty);
            }

            if (_typeMessages.TryGetValue(cause.HitType, out ConfigEntry<string> typeMessage))
            {
                return SafeFormat(typeMessage.Value, playerName, string.Empty);
            }

            if (Log != null)
            {
                Log.LogInfo("No message for hit type '" + cause.HitType + "', using UnknownCause.");
            }

            return SafeFormat(_unknownMessage.Value, playerName, string.Empty);
        }

        private static HitData GetKillingHit(Player player)
        {
            HitData lastHit = null;
            try
            {
                if (_lastHitField != null)
                {
                    lastHit = _lastHitField.GetValue(player) as HitData;
                }
            }
            catch
            {
            }

            return lastHit ?? LastLocalHit;
        }

        private static string GetPrefabName(Character character)
        {
            string name = character.gameObject.name;
            int cloneIndex = name.IndexOf("(Clone)", StringComparison.Ordinal);
            if (cloneIndex >= 0)
            {
                name = name.Substring(0, cloneIndex);
            }

            return name.Trim();
        }

        private string FindCreatureMessage(string prefab)
        {
            if (string.IsNullOrEmpty(prefab))
            {
                return null;
            }

            // Try the full prefab name first, then drop one trailing "_segment"
            // at a time. That maps variants like Fenring_Cultist_Hildir to the
            // Fenring_Cultist entry before falling back to Fenring.
            string candidate = prefab;
            while (!string.IsNullOrEmpty(candidate))
            {
                if (_creatureMessages.TryGetValue(candidate, out string message))
                {
                    return message;
                }

                int separator = candidate.LastIndexOf('_');
                if (separator <= 0)
                {
                    break;
                }

                candidate = candidate.Substring(0, separator);
            }

            return null;
        }

        private void LoadCreatureMessages()
        {
            _creatureMessages.Clear();

            string[] lines = null;
            try
            {
                string directory = Path.GetDirectoryName(Info.Location);
                string path = Path.Combine(directory, CreatureMessagesFileName);
                if (File.Exists(path))
                {
                    lines = File.ReadAllLines(path);
                }
            }
            catch (Exception ex)
            {
                if (Log != null)
                {
                    Log.LogWarning("Couldn't read " + CreatureMessagesFileName + ": " + ex.Message);
                }
            }

            if (lines == null)
            {
                lines = DefaultCreatureMessages.Split('\n');
            }

            foreach (string rawLine in lines)
            {
                string line = rawLine.Trim();
                if (line.Length == 0 || line.StartsWith("#", StringComparison.Ordinal))
                {
                    continue;
                }

                int separator = line.IndexOf('=');
                if (separator <= 0)
                {
                    continue;
                }

                string prefab = line.Substring(0, separator).Trim();
                string message = line.Substring(separator + 1).Trim();
                if (prefab.Length > 0 && message.Length > 0)
                {
                    _creatureMessages[prefab] = message;
                }
            }

            if (Log != null)
            {
                Log.LogInfo("Loaded " + _creatureMessages.Count + " creature-specific death messages.");
            }
        }

        private static string SafeFormat(string format, string name, string other)
        {
            try
            {
                return string.Format(format, name, other);
            }
            catch (FormatException)
            {
                return name + " had fallen";
            }
        }

        private static string SanitizeMessage(string message)
        {
            return message.Replace('<', ' ').Replace('>', ' ');
        }

        private static void ShowCenter(string message)
        {
            if (MessageHud.instance == null || string.IsNullOrEmpty(message))
            {
                return;
            }

            MessageHud.instance.ShowMessage(
                MessageHud.MessageType.Center,
                message,
                0,
                null,
                false,
                true);
        }

        private static void ShowInChat(string message)
        {
            Chat chat = Chat.instance;
            if (chat == null)
            {
                return;
            }

            chat.AddString("<color=" + ChatColor + ">" + SanitizeMessage(message) + "</color>");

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

            hud.ShowMessage(
                MessageHud.MessageType.TopLeft,
                SanitizeMessage(message),
                0,
                null,
                false,
                true);
        }

        // Valheim's built-in "YOU DIED!" center message appears alongside our
        // own message. Drop it once, right after the local player dies.
        private static bool MessageHudShowMessagePrefix(MessageHud.MessageType type, string text)
        {
            try
            {
                if (PendingLocalMessage == null || type != MessageHud.MessageType.Center || text == null)
                {
                    return true;
                }

                if (Time.time - PendingLocalTime > 10f)
                {
                    PendingLocalMessage = null;
                    return true;
                }

                if (!text.Contains("$msg_youdied"))
                {
                    return true;
                }

                PendingLocalMessage = null;
                if (!_loggedYouDiedSuppression && Log != null)
                {
                    _loggedYouDiedSuppression = true;
                    Log.LogInfo("Suppressed Valheim's built-in death message while showing the mod's own.");
                }

                return false;
            }
            catch
            {
                return true;
            }
        }

        private static void CharacterRpcDamagePrefix(Character __instance, HitData hit)
        {
            try
            {
                if (__instance != null &&
                    (UnityEngine.Object)__instance == (UnityEngine.Object)Player.m_localPlayer &&
                    hit != null)
                {
                    LastLocalHit = hit;
                }
            }
            catch
            {
            }
        }

        private void PlayBell()
        {
            if (_bellClip == null || IsHeadless)
            {
                return;
            }

            AudioSource source = Source();
            ApplyEffectsMixer(source);
            source.volume = _volume;
            source.PlayOneShot(_bellClip, 1f);
            _liveSource = source;
        }

        private static AudioSource Source()
        {
            if (_source == null)
            {
                GameObject audioObject = new GameObject("ForWhomTheBellTollsAudio");
                UnityEngine.Object.DontDestroyOnLoad(audioObject);
                _source = audioObject.AddComponent<AudioSource>();
                _source.playOnAwake = false;
                _source.spatialBlend = 0f;
            }

            return _source;
        }

        private static void ApplyEffectsMixer(AudioSource source)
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
                if (!_loggedRouting && Log != null)
                {
                    _loggedRouting = true;
                    Log.LogInfo("Routed the death bell to mixer group '" + group.name + "'.");
                }
            }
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

                _volumeBeforeSettings = _volume;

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

                if (!_loggedSliderInjection && Log != null)
                {
                    _loggedSliderInjection = true;
                    Log.LogInfo("Added the Death Bell volume slider to Valheim's Audio settings.");
                }
            }
            catch (Exception ex)
            {
                if (Log != null)
                {
                    Log.LogError("Failed to add the Death Bell volume slider: " + ex);
                }
            }
        }

        // Valheim's audio sliders preview changes and revert when the player
        // presses Back. Do the same for the Death Bell slider.
        private static void AudioSettingsOnBackPostfix()
        {
            try
            {
                if (_volumeSetting != null &&
                    Mathf.Abs(_volumeSetting.Value - _volumeBeforeSettings) > 0.0001f)
                {
                    _volumeSetting.Value = _volumeBeforeSettings;
                }
            }
            catch (Exception ex)
            {
                if (Log != null)
                {
                    Log.LogError("Failed to restore the Death Bell volume: " + ex);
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
            if (Log != null)
            {
                Log.LogWarning(message);
            }
        }

        private static AudioClip LoadEmbeddedWav(string resourceName, string clipName)
        {
            try
            {
                Stream stream = typeof(ForWhomTheBellTollsPlugin).Assembly.GetManifestResourceStream(resourceName);
                if (stream == null)
                {
                    if (Log != null)
                    {
                        Log.LogError("Embedded sound resource '" + resourceName + "' was not found.");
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
                    if (Log != null)
                    {
                        Log.LogError("Embedded sound '" + resourceName + "' is not a valid RIFF/WAVE file.");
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
                    if (Log != null)
                    {
                        Log.LogError("Embedded sound '" + resourceName + "' is not a 16-bit PCM WAV.");
                    }
                    return null;
                }

                int sampleCount = dataSize / 2;
                int frameCount = sampleCount / channels;
                if (frameCount <= 0 || frameCount * channels != sampleCount)
                {
                    if (Log != null)
                    {
                        Log.LogError(
                            "Embedded sound '" + resourceName +
                            "' has an invalid sample count for " + channels + " channel(s).");
                    }
                    return null;
                }

                float[] samples = new float[sampleCount];
                for (int i = 0; i < sampleCount; i++)
                {
                    samples[i] = BitConverter.ToInt16(bytes, dataOffset + i * 2) / 32768f;
                }

                AudioClip clip = AudioClip.Create(clipName, frameCount, channels, sampleRate, false);
                clip.SetData(samples, 0);
                return clip;
            }
            catch (Exception ex)
            {
                if (Log != null)
                {
                    Log.LogError("Failed to load embedded sound '" + resourceName + "': " + ex);
                }
                return null;
            }
        }
    }
}
