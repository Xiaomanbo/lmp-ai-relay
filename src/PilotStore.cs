using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace LmpAiRelay
{
    public sealed class PilotProfile
    {
        public string Name { get; set; } = "";
        public int Kills { get; set; }
        public int Deaths { get; set; }
        public int Crashes { get; set; }
        public int Balance { get; set; }
        public string Callsign { get; set; } = "";
        public string LastCraft { get; set; } = "";
        public Dictionary<string, int> WeaponKills { get; set; } = new Dictionary<string, int>();
        public string ActiveBetTarget { get; set; } = "";
        public int ActiveBetAmount { get; set; }
        public DateTime? LastBetUtc { get; set; }
        public DateTime CreatedUtc { get; set; }
        public DateTime UpdatedUtc { get; set; }

        public PilotProfile Clone()
        {
            return new PilotProfile
            {
                Name = Name,
                Kills = Kills,
                Deaths = Deaths,
                Crashes = Crashes,
                Balance = Balance,
                Callsign = Callsign,
                LastCraft = LastCraft,
                WeaponKills = WeaponKills == null
                    ? new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
                    : new Dictionary<string, int>(WeaponKills, StringComparer.OrdinalIgnoreCase),
                ActiveBetTarget = ActiveBetTarget,
                ActiveBetAmount = ActiveBetAmount,
                LastBetUtc = LastBetUtc,
                CreatedUtc = CreatedUtc,
                UpdatedUtc = UpdatedUtc
            };
        }
    }

    public sealed class BetSettlement
    {
        public string Player { get; set; } = "";
        public string Target { get; set; } = "";
        public int Bet { get; set; }
        public int Payout { get; set; }
    }

    /// <summary>
    /// 服务器本地飞行员档案 + 虚拟币押注。数据写到 Plugins/AiRelay/profiles.json。
    /// </summary>
    public sealed class PilotStore
    {
        private sealed class StoreFile
        {
            public List<PilotProfile> Profiles { get; set; } = new List<PilotProfile>();
        }

        private readonly object _sync = new object();
        private readonly Dictionary<string, PilotProfile> _profiles =
            new Dictionary<string, PilotProfile>(StringComparer.OrdinalIgnoreCase);

        private string _path = "";
        private int _startingBalance = 1000;
        private int _minBet = 10;
        private int _maxBet = 1000;
        private int _payoutMultiplier = 2;
        private int _cooldownSeconds = 5;

        public void Configure(string path, int startingBalance, int minBet, int maxBet,
            int payoutMultiplier, int cooldownSeconds)
        {
            _path = path ?? "";
            _startingBalance = Math.Max(0, startingBalance);
            _minBet = Math.Max(1, minBet);
            _maxBet = Math.Max(_minBet, maxBet);
            _payoutMultiplier = Math.Max(1, payoutMultiplier);
            _cooldownSeconds = Math.Max(0, cooldownSeconds);
        }

        public void Load()
        {
            lock (_sync)
            {
                _profiles.Clear();
                if (string.IsNullOrWhiteSpace(_path) || !File.Exists(_path)) return;

                try
                {
                    var file = JsonSerializer.Deserialize<StoreFile>(
                        File.ReadAllText(_path),
                        new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                    if (file?.Profiles == null) return;

                    foreach (var profile in file.Profiles)
                    {
                        if (profile == null || string.IsNullOrWhiteSpace(profile.Name)) continue;
                        profile.WeaponKills = profile.WeaponKills == null
                            ? new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
                            : new Dictionary<string, int>(profile.WeaponKills, StringComparer.OrdinalIgnoreCase);
                        if (string.IsNullOrWhiteSpace(profile.Callsign))
                            profile.Callsign = BuildCallsign(profile);
                        _profiles[profile.Name] = profile;
                    }
                }
                catch
                {
                    // 损坏的档案文件不阻止插件启动
                }
            }
        }

        public void Save()
        {
            lock (_sync)
            {
                if (string.IsNullOrWhiteSpace(_path)) return;

                try
                {
                    var dir = Path.GetDirectoryName(_path);
                    if (!string.IsNullOrWhiteSpace(dir)) Directory.CreateDirectory(dir);

                    var file = new StoreFile
                    {
                        Profiles = _profiles.Values
                            .OrderBy(p => p.Name, StringComparer.OrdinalIgnoreCase)
                            .Select(p => p.Clone())
                            .ToList()
                    };

                    var tmp = _path + ".tmp";
                    File.WriteAllText(tmp,
                        JsonSerializer.Serialize(file, new JsonSerializerOptions
                        {
                            WriteIndented = true,
                            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
                        }));
                    File.Move(tmp, _path, true);
                }
                catch
                {
                    // 档案写入失败不影响游戏
                }
            }
        }

        public PilotProfile Get(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return null;
            lock (_sync)
            {
                PilotProfile profile;
                return _profiles.TryGetValue(name, out profile) ? profile.Clone() : null;
            }
        }

        public PilotProfile GetOrCreate(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return null;
            lock (_sync)
            {
                var profile = Ensure(name);
                if (string.IsNullOrWhiteSpace(profile.Callsign))
                    profile.Callsign = BuildCallsign(profile);
                Save();
                return profile.Clone();
            }
        }

        private PilotProfile Ensure(string name)
        {
            PilotProfile profile;
            if (_profiles.TryGetValue(name, out profile)) return profile;

            profile = new PilotProfile
            {
                Name = name,
                Balance = _startingBalance,
                CreatedUtc = DateTime.UtcNow,
                UpdatedUtc = DateTime.UtcNow
            };
            profile.Callsign = BuildCallsign(profile);
            _profiles[name] = profile;
            return profile;
        }

        public void RecordDeath(string victim, string killer, string weapon, string craft, bool isCrash)
        {
            if (string.IsNullOrWhiteSpace(victim)) return;

            lock (_sync)
            {
                var now = DateTime.UtcNow;
                var victimProfile = Ensure(victim);
                victimProfile.Deaths++;
                if (isCrash) victimProfile.Crashes++;
                if (!string.IsNullOrWhiteSpace(craft)) victimProfile.LastCraft = craft;
                victimProfile.UpdatedUtc = now;
                victimProfile.Callsign = BuildCallsign(victimProfile);

                if (!string.IsNullOrWhiteSpace(killer) &&
                    !string.Equals(killer, victim, StringComparison.OrdinalIgnoreCase))
                {
                    var killerProfile = Ensure(killer);
                    killerProfile.Kills++;
                    if (!string.IsNullOrWhiteSpace(weapon))
                    {
                        killerProfile.WeaponKills ??= new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
                        int count;
                        killerProfile.WeaponKills.TryGetValue(weapon, out count);
                        killerProfile.WeaponKills[weapon] = count + 1;
                    }
                    killerProfile.UpdatedUtc = now;
                    killerProfile.Callsign = BuildCallsign(killerProfile);
                }

                Save();
            }
        }

        public List<BetSettlement> SettleBets(string killer)
        {
            if (string.IsNullOrWhiteSpace(killer)) return new List<BetSettlement>();

            lock (_sync)
            {
                var result = new List<BetSettlement>();
                foreach (var profile in _profiles.Values)
                {
                    if (string.IsNullOrWhiteSpace(profile.ActiveBetTarget) ||
                        !string.Equals(profile.ActiveBetTarget, killer, StringComparison.OrdinalIgnoreCase))
                        continue;

                    var bet = Math.Max(0, profile.ActiveBetAmount);
                    var payout = bet * _payoutMultiplier;
                    profile.Balance += payout;
                    profile.ActiveBetTarget = "";
                    profile.ActiveBetAmount = 0;
                    profile.UpdatedUtc = DateTime.UtcNow;
                    result.Add(new BetSettlement
                    {
                        Player = profile.Name,
                        Target = killer,
                        Bet = bet,
                        Payout = payout
                    });
                }

                if (result.Count > 0) Save();
                return result;
            }
        }

        public bool PlaceBet(string player, string target, int amount, out string message)
        {
            message = "";
            if (string.IsNullOrWhiteSpace(player) || string.IsNullOrWhiteSpace(target))
            {
                message = "用法: !bet <玩家> <金额>，或 !bet cancel";
                return false;
            }

            lock (_sync)
            {
                var profile = Ensure(player);
                if (amount < _minBet || amount > _maxBet)
                {
                    message = $"下注金额必须在 {_minBet} 到 {_maxBet} 之间。";
                    return false;
                }

                if (!string.IsNullOrWhiteSpace(profile.ActiveBetTarget))
                {
                    message = $"你已经押了 {profile.ActiveBetAmount} 金币在 {profile.ActiveBetTarget} 身上；先 !bet cancel 或等结算。";
                    return false;
                }

                if (profile.LastBetUtc.HasValue &&
                    (DateTime.UtcNow - profile.LastBetUtc.Value).TotalSeconds < _cooldownSeconds)
                {
                    message = "下注太快了，稍等几秒。";
                    return false;
                }

                if (profile.Balance < amount)
                {
                    message = $"余额不足：你有 {profile.Balance} 金币。";
                    return false;
                }

                profile.Balance -= amount;
                profile.ActiveBetTarget = target;
                profile.ActiveBetAmount = amount;
                profile.LastBetUtc = DateTime.UtcNow;
                profile.UpdatedUtc = DateTime.UtcNow;
                Save();

                message = $"{profile.Name} 押 {amount} 金币：{target} 拿下下一个人头。";
                return true;
            }
        }

        public bool CancelBet(string player, out string message)
        {
            message = "";
            if (string.IsNullOrWhiteSpace(player)) return false;

            lock (_sync)
            {
                var profile = Ensure(player);
                if (string.IsNullOrWhiteSpace(profile.ActiveBetTarget))
                {
                    message = "你当前没有下注。";
                    return false;
                }

                var amount = Math.Max(0, profile.ActiveBetAmount);
                var target = profile.ActiveBetTarget;
                profile.Balance += amount;
                profile.ActiveBetTarget = "";
                profile.ActiveBetAmount = 0;
                profile.UpdatedUtc = DateTime.UtcNow;
                Save();
                message = $"已取消对 {target} 的下注，退回 {amount} 金币。";
                return true;
            }
        }

        public List<PilotProfile> Top(int count)
        {
            lock (_sync)
            {
                return _profiles.Values
                    .OrderByDescending(p => p.Kills)
                    .ThenBy(p => p.Deaths)
                    .ThenBy(p => p.Name, StringComparer.OrdinalIgnoreCase)
                    .Take(Math.Max(1, count))
                    .Select(p => p.Clone())
                    .ToList();
            }
        }

        public bool Has(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return false;
            lock (_sync) return _profiles.ContainsKey(name);
        }

        private static string BuildCallsign(PilotProfile profile)
        {
            var weapon = profile.WeaponKills == null
                ? ""
                : profile.WeaponKills.OrderByDescending(p => p.Value).Select(p => p.Key).FirstOrDefault() ?? "";

            if (profile.Crashes >= 3) return "跑道杀手";
            if (profile.Kills >= 10 && profile.Deaths <= 3) return "空中屠夫";
            if (profile.Kills >= 5 && profile.Kills > profile.Deaths) return "王牌飞行员";
            if (profile.Deaths >= 3 && profile.Kills == 0) return "移动靶机";
            if (weapon.IndexOf("导弹", StringComparison.OrdinalIgnoreCase) >= 0 ||
                weapon.IndexOf("missile", StringComparison.OrdinalIgnoreCase) >= 0 ||
                weapon.IndexOf("AIM", StringComparison.OrdinalIgnoreCase) >= 0 ||
                weapon.IndexOf("AAM", StringComparison.OrdinalIgnoreCase) >= 0)
                return "导弹狂魔";
            if (weapon.IndexOf("机炮", StringComparison.OrdinalIgnoreCase) >= 0 ||
                weapon.IndexOf("gun", StringComparison.OrdinalIgnoreCase) >= 0 ||
                weapon.IndexOf("cannon", StringComparison.OrdinalIgnoreCase) >= 0)
                return "机炮艺术家";
            if (profile.Kills > 0) return "空战新星";
            return "试飞员";
        }
    }
}
