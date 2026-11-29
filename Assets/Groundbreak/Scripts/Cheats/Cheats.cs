using System;
using System.Collections.Generic;
using UnityEngine;

namespace Groundbreak
{
    /// <summary>
    /// Player-facing cheats (menu: <see cref="CheatMenu"/>, F1). Every cheat goes through the real systems (wallet, Finance,
    /// Company, GameClock, SeasonWeather, Stockpile, ToolFactory/ToolBelt, ConcreteElement, Inspections, YardFleetRuntime, Town)
    /// and marks the game with <see cref="CheatsUsed"/>, which is saved under the "cheats" save key together with the toggles.
    /// </summary>
    public static class Cheats
    {
        /// <summary>True once any cheat was used in this game (saved; a new game clears it).</summary>
        public static bool CheatsUsed;

        public static readonly int[] MoneySteps = { 1000, 10000, 100000, 1000000 };
        public const float FastWalkFactor = 2.5f;
        public const float FlySpeed = 8f, FlyBoost = 3f;

        static void Used() { CheatsUsed = true; }

        // ------------------------------------------------------------------ money

        public static string AddMoney(int amount)
        {
            if (amount <= 0) return "Nothing to add.";
            Used();
            Game.Wallet.Add(amount, "Cheat: cash");
            return $"Added ${amount:N0}.";
        }

        /// <summary>Pays every open loan through Finance.PayOff, with the payoff amount granted first (the cheat is free).</summary>
        public static string PayOffAllLoans()
        {
            if (Finance.Loans.Count == 0) return "No loans to pay off.";
            Used();
            int n = 0, total = 0;
            foreach (var l in new List<Loan>(Finance.Loans))
            {
                int due = Mathf.CeilToInt(l.Balance);
                Game.Wallet.Add(due, "Cheat: loan payoff funds");
                if (Finance.PayOff(l, out _)) { n++; total += due; }
            }
            return $"Paid off {n} loan(s), ${total:N0}.";
        }

        // ------------------------------------------------------------------ career

        public static string MaxReputation()
        {
            Used();
            Company.Reputation = 100;
            Company.RecomputeStage();
            return "Reputation 100.";
        }

        /// <summary>Sets the company stage (up or down) and refreshes the job boards the stage feeds.</summary>
        public static string SetStage(CompanyStage stage)
        {
            Used();
            Company.Stage = stage;
            RefreshBoards();
            Company.NotifyChanged();
            return $"Company stage: {stage}.";
        }

        /// <summary>Blueprints, plan groups and job kinds are gated by company stage and reputation: top both out.
        /// Yard levels and vehicles are only gated by money and stage.</summary>
        public static string UnlockEverything()
        {
            Used();
            Company.Reputation = 100;
            Company.Stage = CompanyStage.Developer;
            RefreshBoards();
            Company.NotifyChanged();
            return "Developer stage + reputation 100: every blueprint, plan and job type is open.";
        }

        static void RefreshBoards()
        {
            // Company.StageChanged can only be raised by Company itself; call the public generators its listeners use.
            Try(JobCatalog.Generate);
            if (Company.Stage >= CompanyStage.Builder) Try(Builder.RefreshOffers);
            Try(LandOffers.Refresh);
        }

        static void Try(Action a) { try { a(); } catch (Exception e) { Debug.LogWarning("[Cheats] " + e.Message); } }

        // ------------------------------------------------------------------ time, season, weather

        public static string SkipHours(float hours)
        {
            if (GameClock.I == null) return "No game clock.";
            Used();
            ConcreteTime.Skip(hours * 60f);
            return "Now " + GameClock.I.TimeLabel;
        }

        public static string SkipToNextMorning()
        {
            var c = GameClock.I; if (c == null) return "No game clock.";
            float h = c.Hours < 7f ? 7f - c.Hours : 24f - c.Hours + 7f;
            return SkipHours(h);
        }

        public static readonly Seasons[] SeasonList = { Seasons.Spring, Seasons.Summer, Seasons.Fall, Seasons.Winter };
        static int FirstMonth(Seasons s) => s == Seasons.Spring ? 2 : s == Seasons.Summer ? 5 : s == Seasons.Fall ? 8 : 11;

        /// <summary>Career: the calendar jumps forward to the first day of the season's first month (deadlines keep running).
        /// Free Build: the month picker moves to the middle month of the season.</summary>
        public static string SetSeason(Seasons s)
        {
            Used();
            if (!GameSettings.IsCareer)
            {
                SeasonWeather.FreeMonth = FirstMonth(s) + 1 == 12 ? 0 : FirstMonth(s) + 1;
                return $"Free Build month: {Climate.MonthNames[SeasonWeather.FreeMonth]} ({s}).";
            }
            var c = GameClock.I; if (c == null) return "No game clock.";
            if (SeasonWeather.Override == null && SeasonWeather.Season == s) return $"It is already {s}.";
            int m = FirstMonth(s), k = (Mathf.Max(1, c.Day) - 1) / 30 + 1;
            while ((k + 3) % 12 != m) k++;               // JobCatalog.Month: day 1 = April 1, 30-day months
            int target = k * 30 + 1;
            float minutes = ((target - c.Day) * 24f + (7f - c.Hours)) * 60f;
            ConcreteTime.Skip(minutes);
            SeasonWeather.Override = null;
            return $"Skipped to {Climate.DateLabel(c.Day)} ({s}).";
        }

        static int _weatherDay = -1;
        /// <summary>Sets today's sky. Career: a whole-day <see cref="SeasonWeather.Override"/> that ends at midnight
        /// (not saved). Free Build: the Free Build sky picker (saved with the game). Null = back to the forecast.</summary>
        public static string SetWeather(Sky? sky)
        {
            Used();
            if (!GameSettings.IsCareer)
            {
                SeasonWeather.Override = null; _weatherDay = -1;
                SeasonWeather.FreeSky = sky ?? Sky.Clear; SeasonWeather.FreeStorm = StormKind.None;
                return $"Free Build sky: {SeasonWeather.FreeSky}.";
            }
            if (sky == null) { SeasonWeather.Override = null; _weatherDay = -1; return "Weather back to the forecast."; }
            SeasonWeather.Override = null;
            var w = SeasonWeather.Today.Clone();
            w.Day = SeasonWeather.Day; w.Sky = sky.Value; w.Storm = StormKind.None;
            if (w.Wet)
            {
                w.PrecipIn = 0.5f; w.PrecipStart = 0f; w.PrecipEnd = 24f;
                if (w.IsSnow && w.HighF > 34f) { w.HighF = 30f; w.LowF = Mathf.Min(w.LowF, 20f); }
                if (!w.IsSnow && w.LowF < 36f) { w.LowF = 36f; w.HighF = Mathf.Max(w.HighF, 44f); }
            }
            else { w.PrecipIn = 0f; w.PrecipStart = w.PrecipEnd = -1f; }
            SeasonWeather.Override = w; _weatherDay = w.Day;
            return $"Weather today: {w.SkyLabel}.";
        }

        static bool _freeze;
        static GameClock _frozenClock;
        /// <summary>Stops the game clock (GameClock component disabled). Time skips still work.</summary>
        public static bool FreezeTime { get => _freeze; set { if (value) Used(); _freeze = value; ApplyFreeze(); } }

        static void ApplyFreeze()
        {
            var c = GameClock.I;
            if (_freeze && c != null && c.enabled) { c.enabled = false; _frozenClock = c; }
            if (!_freeze && _frozenClock != null) { _frozenClock.enabled = true; _frozenClock = null; }
        }

        // ------------------------------------------------------------------ building

        static bool _freeBuild;
        /// <summary>Free building: the sandbox's existing switches - unlimited money (wallet topped up, no daily costs or fees)
        /// plus the trades' free-stock switches (MEP routing, finish work, framing jobs).</summary>
        public static bool FreeBuild
        {
            get => _freeBuild;
            set
            {
                if (value) Used();
                bool was = _freeBuild; _freeBuild = value;
                if (value || was)
                {
                    GameSettings.UnlimitedMoney = value; MepStock.Free = value; FinishStock.Unlimited = value; FramingJob.RequireStock = !value;
                }
            }
        }

        public static bool Relaxed { get => GameSettings.Relaxed; set { if (value) Used(); GameSettings.Relaxed = value; } }

        /// <summary>Adds a stack of every catalog material to site stock (1,000 of consumables).</summary>
        public static string FillStock(int each = 50)
        {
            Used();
            int n = 0;
            foreach (var d in Catalog.All) { Game.Stock.Add(d.Id, d.Category == PieceCategory.Consumable ? each * 20 : each); n++; }
            return $"Added {each} of each of {n} materials to site stock.";
        }

        /// <summary>Every tool-shop item the belt doesn't own yet, created by ToolFactory and added to the belt.</summary>
        public static string GiveAllTools()
        {
            var belt = Game.Belt; if (belt == null) return "No tool belt.";
            Used();
            int n = 0;
            foreach (var item in new List<ToolShopItem>(ToolFactory.ShopItems))
            {
                if (belt.Owned.Exists(t => t != null && t.Id == item.Id)) continue;
                Tool t;
                try { t = ToolFactory.Create(item.Id); } catch (Exception e) { Debug.LogWarning($"[Cheats] tool {item.Id}: {e.Message}"); continue; }
                if (t == null) continue;
                belt.AddTool(t); n++;
            }
            return n == 0 ? "You already own every tool." : $"Added {n} tools (Tab: tool list).";
        }

        /// <summary>Ages every slab/footing on site to 28 days, moist-cured (full design strength).</summary>
        public static string CureConcrete()
        {
            Used();
            int n = 0;
            foreach (var e in new List<ConcreteElement>(ConcreteElement.All))
            {
                if (e == null) continue;
                e.CureLagMinutes = 0f; e.WetCured = true;
                e.PouredAt = Mathf.Min(e.PouredAt, ConcreteTime.Now - 28f * 1440f);
                e.ApplyLook(e.GetComponent<MeshRenderer>());
                n++;
            }
            return n == 0 ? "No concrete on site." : $"{n} concrete element(s) fully cured.";
        }

        /// <summary>Signs off the current inspection phase through Inspections.Inspect, the way "inspections off" does.</summary>
        public static string PassInspection()
        {
            var ph = Inspections.CurrentPhase;
            if (!ph.HasValue) return "No inspection pending.";
            if (InspectorNpc.Busy) return "The inspector is on site: let the walk finish.";
            Used();
            bool was = GameSettings.InspectionsEnabled;
            GameSettings.InspectionsEnabled = false;
            try { Inspections.Inspect(ph.Value); }
            finally { GameSettings.InspectionsEnabled = was; }
            return $"{Inspections.Label(ph.Value)} inspection passed.";
        }

        // ------------------------------------------------------------------ player

        static bool _fly, _fast;
        public static bool Fly { get => _fly; set { if (value) Used(); _fly = value; } }
        public static bool FastWalk { get => _fast; set { if (value) Used(); _fast = value; } }

        static bool InVan => WorkVan.I != null && WorkVan.I.Driving;

        public static string TeleportJobSite()
        {
            if (Game.Player == null) return "No player.";
            if (InVan) return "Get out of the van first.";
            foreach (var j in Company.ActiveJobs)
                if (j != null && j.WorldPos != Vector3.zero) { Used(); MovePlayer(j.WorldPos, null); return "At the job: " + (string.IsNullOrEmpty(j.Address) ? j.Title : j.Address); }
            if (Site.Lot.HasValue)
            {
                Used();
                var r = Site.Lot.Value;
                MovePlayer(new Vector3(r.center.x, 0f, r.yMin + 1f), 0f);
                return "At the lot: " + Site.LotName;
            }
            return "No active job site.";
        }

        public static string TeleportYard()
        {
            if (InVan) return "Get out of the van first.";
            if (!YardFleetRuntime.GoToYard(out var msg)) return msg;
            Used(); AfterMove();
            return msg;
        }

        public static string TeleportHome()
        {
            if (Game.Player == null) return "No player.";
            if (InVan) return "Get out of the van first.";
            Used();
            var home = Town.Home;
            if (home != null) { MovePlayer(home.Parking + home.Rotation * new Vector3(-2.2f, 0f, 0f), home.ParkingYaw); return "Home: " + home.Address; }
            MovePlayer(new Vector3(0f, 0f, -4f), 0f);
            return "Back at the starting spot.";
        }

        /// <summary>Puts the player's feet on the highest surface at (x, z).</summary>
        static void MovePlayer(Vector3 pos, float? yaw)
        {
            var p = Game.Player; if (p == null) return;
            float y = GroundSafety.SurfaceAt(pos.x, pos.z);
            if (Physics.Raycast(new Vector3(pos.x, y + 200f, pos.z), Vector3.down, out var hit, 400f, Physics.DefaultRaycastLayers & ~(1 << 2), QueryTriggerInteraction.Ignore))
                y = Mathf.Max(y, hit.point.y);
            var cc = p.GetComponent<CharacterController>();
            if (cc != null) cc.enabled = false;
            p.transform.position = new Vector3(pos.x, y + 0.05f, pos.z);
            if (yaw.HasValue) { p.SetLook(yaw.Value, 0f); _flyYaw = yaw.Value; _flyPitch = 0f; }
            if (cc != null) cc.enabled = !_flying;
            Physics.SyncTransforms();
        }

        static void AfterMove()
        {
            var p = Game.Player; if (p == null) return;
            if (_flying) { var cc = p.GetComponent<CharacterController>(); if (cc != null) cc.enabled = false; _flyYaw = p.transform.eulerAngles.y; }
        }

        // ------------------------------------------------------------------ per-frame (CheatMenu.Update)

        static PlayerRig _flying, _fastRig;
        static float _flyYaw, _flyPitch, _baseWalk, _baseSprint;
        public static bool Flying => _flying != null;

        public static void Tick()
        {
            ApplyFreeze();
            if (_weatherDay >= 0 && (SeasonWeather.Override == null || SeasonWeather.Day != _weatherDay))
            {
                if (SeasonWeather.Override != null && SeasonWeather.Override.Day == _weatherDay) SeasonWeather.Override = null;
                _weatherDay = -1;
            }
            var p = Game.Player;
            // fast walk: scale the rig's own speeds, put them back when off (or when the rig changes)
            if (_fastRig != null && (!_fast || _fastRig != p)) { _fastRig.WalkSpeed = _baseWalk; _fastRig.SprintSpeed = _baseSprint; _fastRig = null; }
            if (_fast && p != null && _fastRig == null)
            {
                _fastRig = p; _baseWalk = p.WalkSpeed; _baseSprint = p.SprintSpeed;
                p.WalkSpeed *= FastWalkFactor; p.SprintSpeed *= FastWalkFactor;
            }
            TickFly(p);
        }

        static void TickFly(PlayerRig p)
        {
            bool want = _fly && p != null && !InVan;
            if (_flying != null && (!want || _flying != p)) StopFly();
            if (!want) return;
            if (_flying == null) StartFly(p);

            if (Game.UIOpen) { Cursor.lockState = CursorLockMode.None; Cursor.visible = true; }
            else
            {
                Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false;
                Vector2 d = GInput.MouseDelta * p.Sensitivity;
                _flyYaw += d.x; _flyPitch = Mathf.Clamp(_flyPitch - d.y, -85f, 85f);
            }
            p.SetLook(_flyYaw, _flyPitch);
            if (Game.UIOpen) return;
            Vector3 move = Vector3.zero;
            if (GInput.GetKey(KeyCode.W)) move.z += 1;
            if (GInput.GetKey(KeyCode.S)) move.z -= 1;
            if (GInput.GetKey(KeyCode.D)) move.x += 1;
            if (GInput.GetKey(KeyCode.A)) move.x -= 1;
            if (GInput.GetKey(KeyCode.Space)) move.y += 1;
            if (GInput.GetKey(KeyCode.C) || GInput.Ctrl) move.y -= 1;
            var cam = p.Cam != null ? p.Cam.transform : p.transform;
            Vector3 v = cam.forward * move.z + cam.right * move.x + Vector3.up * move.y;
            v = Vector3.ClampMagnitude(v, 1f) * FlySpeed * (GInput.Shift ? FlyBoost : 1f);
            p.transform.position += v * Time.deltaTime;
        }

        static void StartFly(PlayerRig p)
        {
            _flying = p;
            _flyYaw = p.transform.eulerAngles.y;
            float pitch = p.Cam != null ? p.Cam.transform.localEulerAngles.x : 0f;
            _flyPitch = pitch > 180f ? pitch - 360f : pitch;
            p.enabled = false;                                        // PlayerRig: no gravity, no CharacterController.Move
            var cc = p.GetComponent<CharacterController>(); if (cc != null) cc.enabled = false;   // no-clip
        }

        static void StopFly()
        {
            var p = _flying; _flying = null;
            if (p == null) return;
            var cc = p.GetComponent<CharacterController>(); if (cc != null) cc.enabled = true;
            p.SetLook(_flyYaw, _flyPitch);
            p.enabled = true;
            Physics.SyncTransforms();
        }

        // ------------------------------------------------------------------ state + save

        /// <summary>Turns every toggle off (undoing what it changed) and clears the flag: new game / tests.</summary>
        public static void ResetAll()
        {
            FreeBuild = false; _fly = false; _fast = false; _freeze = false;
            Tick();
            if (_weatherDay >= 0) { SeasonWeather.Override = null; _weatherDay = -1; }
            CheatsUsed = false;
        }

        [Serializable] public class Data { public bool used, freeBuild, fly, fast, freeze; }

        public static string Save() => JsonUtility.ToJson(new Data { used = CheatsUsed, freeBuild = _freeBuild, fly = _fly, fast = _fast, freeze = _freeze });

        public static void Load(string json)
        {
            var d = string.IsNullOrEmpty(json) ? new Data() : JsonUtility.FromJson<Data>(json);
            FreeBuild = d.freeBuild;
            _fly = d.fly; _fast = d.fast; _freeze = d.freeze;
            if (_weatherDay >= 0) { SeasonWeather.Override = null; _weatherDay = -1; }
            CheatsUsed = d.used;
            Tick();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void StaticReset()
        {
            CheatsUsed = false; _freeBuild = false; _fly = false; _fast = false; _freeze = false;
            _frozenClock = null; _flying = null; _fastRig = null; _weatherDay = -1;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Init()
        {
            SaveSystem.RegisterExtension("cheats", Save, Load);
            Tablet.AddHelp("F1 - cheat menu (money, career stage, time, weather, tools, fly...). A game that used cheats is marked \"cheats used\".");
        }
    }
}
