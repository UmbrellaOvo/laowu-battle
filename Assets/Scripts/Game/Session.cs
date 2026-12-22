using System;
using LaoWu.Core;
using LaoWu.Core.Net;
using UnityEngine.SceneManagement;

namespace LaoWu.Game
{
    public enum GameMode
    {
        Practice = 0,
        OfficialHost = 1,
        OfficialClient = 2
    }

    /// <summary>Cross-scene state: chosen mode, match config, and live network objects.</summary>
    public static class Session
    {
        public static GameMode Mode = GameMode.Practice;
        public static MatchConfig Config;
        public static string[] PlayerNames;
        public static int PracticeAiCount = 12;
        public static int LocalPlayerSlot = 0;
        public static string PlayerName = "";
        public static MatchHost Host;
        public static MatchClient Client;

        public static string LastAddress = "";
        // Match settings chosen in the main menu (persisted in laowu_last.txt)
        public static int SettingAiAggression = 2; // 0 none, 1 passive, 2 default, 3 strong
        public static int SettingTimeFlow = 0;     // 0 default, 1 x1.5, 2 frozen day, 3 hold midnight
        public static int SettingMapEvents = 0;    // 0 default, 1 more dangerous
        public static int SettingRulePenalty = 1;  // 0 cancel rules, 1 default protest, 2 attacked, 3 flash
        private static bool _prefsLoaded;

        /// <summary>Loads the last used address/nickname from a small file next to the game data folder (stays on D:).</summary>
        public static void LoadPrefs()
        {
            if (_prefsLoaded) return;
            _prefsLoaded = true;
            try
            {
                string dir = System.IO.Path.GetDirectoryName(UnityEngine.Application.dataPath);
                string file = System.IO.Path.Combine(dir ?? ".", "laowu_last.txt");
                if (!System.IO.File.Exists(file)) return;
                string[] lines = System.IO.File.ReadAllLines(file);
                if (lines.Length > 0) LastAddress = lines[0].Trim();
                if (lines.Length > 1 && !string.IsNullOrEmpty(lines[1].Trim())) PlayerName = lines[1].Trim();
                int v;
                if (lines.Length > 2 && int.TryParse(lines[2].Trim(), out v)) SettingAiAggression = Math.Max(0, Math.Min(3, v));
                if (lines.Length > 3 && int.TryParse(lines[3].Trim(), out v)) SettingTimeFlow = Math.Max(0, Math.Min(3, v));
                if (lines.Length > 4 && int.TryParse(lines[4].Trim(), out v)) SettingMapEvents = Math.Max(0, Math.Min(1, v));
                if (lines.Length > 5 && int.TryParse(lines[5].Trim(), out v)) SettingRulePenalty = Math.Max(0, Math.Min(3, v));
            }
            catch { }
        }

        public static void SavePrefs(string address = null)
        {
            LoadPrefs();
            if (address != null) LastAddress = address.Trim();
            try
            {
                string dir = System.IO.Path.GetDirectoryName(UnityEngine.Application.dataPath);
                string file = System.IO.Path.Combine(dir ?? ".", "laowu_last.txt");
                string name = string.IsNullOrEmpty(PlayerName) ? EnsurePlayerName() : PlayerName;
                System.IO.File.WriteAllLines(file, new[]
                {
                    LastAddress ?? "", name,
                    SettingAiAggression.ToString(), SettingTimeFlow.ToString(), SettingMapEvents.ToString(), SettingRulePenalty.ToString()
                });
            }
            catch { }
        }

        public static string EnsurePlayerName()
        {
            LoadPrefs();
            if (string.IsNullOrEmpty(PlayerName))
            {
                PlayerName = "老吴" + new System.Random().Next(10, 100);
            }
            return PlayerName;
        }

        public static MatchConfig CreatePracticeConfig(int aiCount)
        {
            int ai = Math.Max(1, Math.Min(aiCount, 119));
            return new MatchConfig
            {
                PracticeMode = true,
                HumanPlayers = 1,
                AiCount = ai,
                AutoAiCount = false,
                MatchDuration = 600f,
                StartCountdown = 3f,
                FirstRuleDelay = 8f,
                RuleInterval = 11f,
                AiAggressionMode = SettingAiAggression,
                TimeFlowMode = SettingTimeFlow,
                MapEventMode = SettingMapEvents,
                RuleViolationPenalty = SettingRulePenalty,
                Seed = unchecked((int)DateTime.Now.Ticks)
            };
        }

        public static MatchConfig CreateOfficialConfig(int humanCount, float aiMultiplier)
        {
            return new MatchConfig
            {
                PracticeMode = false,
                HumanPlayers = Math.Max(1, Math.Min(humanCount, NetMsg.MaxPlayers)),
                AutoAiCount = true,
                AiMultiplier = Math.Max(10f, Math.Min(20f, aiMultiplier)),
                MaxCats = 120,
                MatchDuration = 600f,
                StartCountdown = 3f,
                FirstRuleDelay = 8f,
                RuleInterval = 11f,
                AiAggressionMode = SettingAiAggression,
                TimeFlowMode = SettingTimeFlow,
                MapEventMode = SettingMapEvents,
                RuleViolationPenalty = SettingRulePenalty,
                Seed = unchecked((int)DateTime.Now.Ticks)
            };
        }

        public static void StartPractice(int aiCount)
        {
            StopNet();
            PracticeAiCount = Math.Max(1, Math.Min(aiCount, 119));
            Mode = GameMode.Practice;
            Config = CreatePracticeConfig(PracticeAiCount);
            PlayerNames = new[] { "玩家1" };
            LocalPlayerSlot = 0;
            SceneManager.LoadScene("Game");
        }

        public static void StartOfficialHost(MatchHost host, MatchConfig cfg, string[] names)
        {
            Client = null;
            Host = host;
            Mode = GameMode.OfficialHost;
            Config = cfg;
            PlayerNames = names;
            LocalPlayerSlot = 0;
            SceneManager.LoadScene("Game");
        }

        public static void StartOfficialClient(MatchClient client)
        {
            Host = null;
            Client = client;
            Mode = GameMode.OfficialClient;
            Config = client != null ? client.Config : null;
            PlayerNames = null;
            LocalPlayerSlot = client != null ? client.LocalSlot : 0;
            SceneManager.LoadScene("Game");
        }

        public static void StopNet()
        {
            MatchHost h = Host;
            Host = null;
            if (h != null)
            {
                try { h.Dispose(); } catch { }
            }
            MatchClient c = Client;
            Client = null;
            if (c != null)
            {
                try { c.Dispose(); } catch { }
            }
        }

        public static void ReturnToMenu()
        {
            StopNet();
            Config = null;
            PlayerNames = null;
            LocalPlayerSlot = 0;
            Mode = GameMode.Practice;
            SceneManager.LoadScene("MainMenu");
        }
    }
}
