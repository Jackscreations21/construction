using System.Collections;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Groundbreak.Tests
{
    /// <summary>F1 cheat menu: open/close + UI state, money, stage, time skips, give-all-tools, inspection pass, fly, and the
    /// saved "cheats used" flag. Shots (Logs/shots): cheat_fly_view (batchmode camera render while flying) and cheat_menu
    /// (the IMGUI window; windowed editor only - IMGUI does not run in -batchmode).</summary>
    public class CheatMenuTests
    {
        int _money, _rep, _day; float _hours; CompanyStage _stage; GameMode _mode; bool _unlimited, _relaxed;
        Tool[] _slots; List<Tool> _owned; int _active;

        static IEnumerator Frames(int n) { for (int i = 0; i < n; i++) yield return null; }
        static string ShotDir { get { var d = Path.Combine(Application.dataPath, "..", "Logs", "shots"); Directory.CreateDirectory(d); return d; } }

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            yield return Frames(3);
            if (MainMenu.Showing) MainMenu.I.Hide();
            if (Tablet.I != null && Tablet.I.IsOpen) Tablet.I.Close();
            yield return Frames(2);
            _money = Game.Wallet.Money; _rep = Company.Reputation; _stage = Company.Stage; _mode = GameSettings.Mode;
            _unlimited = GameSettings.UnlimitedMoney; _relaxed = GameSettings.Relaxed;
            if (GameClock.I != null) { _day = GameClock.I.Day; _hours = GameClock.I.Hours; }
            if (Game.Belt != null) { _slots = (Tool[])Game.Belt.Slots.Clone(); _owned = new List<Tool>(Game.Belt.Owned); _active = Game.Belt.ActiveIndex; }
            GameSettings.UnlimitedMoney = false;
            Cheats.ResetAll();
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (CheatMenu.I != null && CheatMenu.I.IsOpen) CheatMenu.I.Close();
            if (Tablet.I != null && Tablet.I.IsOpen) Tablet.I.Close();
            Cheats.ResetAll();
            yield return Frames(3);
            Game.Wallet = new Wallet(_money);
            Company.Stage = _stage; Company.Reputation = _rep; GameSettings.Mode = _mode;
            GameSettings.UnlimitedMoney = _unlimited; GameSettings.Relaxed = _relaxed;
            SeasonWeather.Override = null;
            if (GameClock.I != null) { GameClock.I.Day = _day; GameClock.I.Hours = _hours; GameClock.I.enabled = true; }
            if (Game.Belt != null && _slots != null)
            {
                Game.Belt.Owned.Clear(); Game.Belt.Owned.AddRange(_owned);
                for (int i = 0; i < ToolBelt.SlotCount; i++) Game.Belt.Slots[i] = _slots[i];
                Game.Belt.Select(_active);
            }
            yield return FinishTestKit.CleanScene();
        }

        [UnityTest]
        public IEnumerator MenuOpensClosesAndHoldsUI()
        {
            Assert.NotNull(CheatMenu.I, "cheat menu bootstrapped");
            Assert.IsFalse(Game.UIOpen, "no UI open at start");
            Assert.IsTrue(CheatMenu.I.Open(), "opens");
            yield return Frames(2);
            Assert.IsTrue(CheatMenu.I.IsOpen);
            Assert.IsTrue(Game.UIOpen, "menu counts as a full-screen UI");
            Assert.AreEqual(CursorLockMode.None, Cursor.lockState, "cursor free");
            Tablet.I.ToggleFromKey();
            Assert.IsFalse(Tablet.I.IsOpen, "tablet doesn't open over the cheat menu");
            CheatMenu.I.Toggle();
            Assert.IsFalse(CheatMenu.I.IsOpen, "F1 toggle closes");
            yield return Frames(3);
            Assert.IsFalse(Game.UIOpen, "UI state released after closing");

            Tablet.I.Open();
            yield return Frames(2);
            Assert.IsFalse(CheatMenu.I.Open(), "won't open over the tablet");
            Assert.IsFalse(CheatMenu.I.IsOpen);
            Tablet.I.Close();
            yield return Frames(3);
            Assert.IsFalse(Game.UIOpen);
            Assert.IsFalse(Cheats.CheatsUsed, "opening the menu alone is not a cheat");
        }

        [Test]
        public void AddMoneyIsExact()
        {
            foreach (int a in Cheats.MoneySteps)
            {
                int before = Game.Wallet.Money;
                Cheats.AddMoney(a);
                Assert.AreEqual(before + a, Game.Wallet.Money, $"+{a}");
            }
            Assert.IsTrue(Cheats.CheatsUsed, "marks the game");
        }

        [Test]
        public void PayOffLoansClearsDebt()
        {
            Finance.Loans.Add(new Loan { Id = "cheat-test", Label = "Test loan", Kind = "bank", Principal = 5000, Balance = 5000, Apr = 0.1f, TermDays = 30, Payment = 180 });
            int before = Game.Wallet.Money;
            Cheats.PayOffAllLoans();
            Assert.AreEqual(0, Finance.Loans.Count, "no loans left");
            Assert.AreEqual(before, Game.Wallet.Money, "payoff is free");
        }

        [Test]
        public void SetStageAndReputation()
        {
            foreach (CompanyStage s in System.Enum.GetValues(typeof(CompanyStage)))
            {
                Cheats.SetStage(s);
                Assert.AreEqual(s, Company.Stage);
            }
            Cheats.SetStage(CompanyStage.Handyman);
            Assert.AreEqual(CompanyStage.Handyman, Company.Stage, "stage can go down");
            Cheats.MaxReputation();
            Assert.AreEqual(100, Company.Reputation);
            Cheats.UnlockEverything();
            Assert.AreEqual(CompanyStage.Developer, Company.Stage);
        }

        [UnityTest]
        public IEnumerator TimeSkipsAdvanceCalendar()
        {
            var c = GameClock.I; Assert.NotNull(c, "clock");
            c.Day = 3; c.Hours = 10f;
            Cheats.SkipHours(1f);
            Assert.AreEqual(11f, c.Hours, 0.01f);
            Cheats.SkipToNextMorning();
            Assert.AreEqual(4, c.Day); Assert.AreEqual(7f, c.Hours, 0.01f);
            Cheats.SkipHours(24f);
            Assert.AreEqual(5, c.Day);
            Cheats.SkipHours(24f * 7f);
            Assert.AreEqual(12, c.Day);

            Cheats.FreezeTime = true;
            yield return Frames(2);
            float h = c.Hours;
            yield return new WaitForSeconds(0.5f);
            Assert.AreEqual(h, c.Hours, 1e-5f, "frozen clock doesn't move");
            Cheats.SkipHours(2f);
            Assert.AreEqual(h + 2f, c.Hours, 0.01f, "skips still work while frozen");
            Cheats.FreezeTime = false;
            yield return Frames(2);
            Assert.IsTrue(c.enabled, "clock running again");

            GameSettings.Mode = GameMode.Career;
            c.Day = 1; c.Hours = 9f;                         // April 1 (spring)
            Cheats.SetSeason(Seasons.Winter);
            Assert.AreEqual(Seasons.Winter, SeasonWeather.Season, "career season jump");
            Assert.AreEqual(241, c.Day, "December 1");
            Cheats.SetWeather(Sky.Snow);
            Assert.IsTrue(SeasonWeather.Today.IsSnow, "snow today");
            Cheats.SetWeather(null);
            Assert.IsNull(SeasonWeather.Override);
        }

        [Test]
        public void GiveAllToolsGivesEveryShopTool()
        {
            var belt = Game.Belt; Assert.NotNull(belt, "belt");
            belt.Owned.RemoveAll(t => t != null && t.Id == "nailer");
            for (int i = 0; i < ToolBelt.SlotCount; i++) if (belt.Slots[i] != null && belt.Slots[i].Id == "nailer") belt.Slots[i] = null;
            int before = belt.Owned.Count;
            Cheats.GiveAllTools();
            Assert.Greater(belt.Owned.Count, before, "tools added");
            foreach (var item in ToolFactory.ShopItems)
            {
                if (ToolFactory.Create(item.Id) == null) continue;
                Assert.IsTrue(belt.Owned.Exists(t => t != null && t.Id == item.Id), "owns " + item.Id);
            }
            int count = belt.Owned.Count;
            Cheats.GiveAllTools();
            Assert.AreEqual(count, belt.Owned.Count, "no duplicates");
        }

        [Test]
        public void PassInspectionSignsOffCurrentPhase()
        {
            Inspections.ResetState();
            var ph = Inspections.CurrentPhase; Assert.IsTrue(ph.HasValue);
            Cheats.PassInspection();
            Assert.IsTrue(Inspections.IsPassed(ph.Value), "phase passed");
            Assert.IsTrue(GameSettings.InspectionsEnabled, "inspection setting restored");
            Inspections.ResetState();
        }

        [Test]
        public void CheatsUsedFlagSavesAndLoads()
        {
            Cheats.AddMoney(1000);
            Cheats.FastWalk = true;
            var file = SaveSystem.Capture();
            var kv = file.ext.Find(e => e.key == "cheats");
            Assert.NotNull(kv, "cheats save section");
            Cheats.ResetAll();
            Assert.IsFalse(Cheats.CheatsUsed);
            Cheats.Load(kv.value);
            Assert.IsTrue(Cheats.CheatsUsed, "flag restored");
            Assert.IsTrue(Cheats.FastWalk, "toggle restored");
            Cheats.Load(null);                                // new game / old save
            Assert.IsFalse(Cheats.CheatsUsed, "new game is clean");
            Assert.IsFalse(Cheats.FastWalk);
        }

        [UnityTest]
        public IEnumerator FlyAndFastWalkUseThePlayerRig()
        {
            var p = Game.Player; Assert.NotNull(p, "player");
            float walk = p.WalkSpeed;
            Cheats.FastWalk = true;
            yield return Frames(2);
            Assert.AreEqual(walk * Cheats.FastWalkFactor, p.WalkSpeed, 0.01f, "fast walk");
            Cheats.FastWalk = false;
            yield return Frames(2);
            Assert.AreEqual(walk, p.WalkSpeed, 0.01f, "speed restored");

            p.SetLook(15f, 35f);                              // flying keeps the look it starts with
            Cheats.Fly = true;
            yield return Frames(2);
            Assert.IsTrue(Cheats.Flying);
            Assert.IsFalse(p.enabled, "rig paused while flying");
            Assert.IsFalse(p.GetComponent<CharacterController>().enabled, "no-clip");
            p.transform.position = new Vector3(-3f, 9f, -16f);
            yield return Frames(30);
            Assert.AreEqual(9f, p.transform.position.y, 0.01f, "no gravity while flying");
            Shot(p, "cheat_fly_view");
            Cheats.Fly = false;
            yield return Frames(2);
            Assert.IsTrue(p.enabled && p.GetComponent<CharacterController>().enabled, "walking again");
        }

        static void Shot(PlayerRig p, string name)
        {
            var rt = new RenderTexture(1280, 720, 24);
            var prev = p.Cam.targetTexture; p.Cam.targetTexture = rt; p.Cam.Render(); p.Cam.targetTexture = prev;
            RenderTexture.active = rt;
            var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0); tex.Apply();
            RenderTexture.active = null;
            File.WriteAllBytes(Path.Combine(ShotDir, name + ".png"), tex.EncodeToPNG());
            Object.Destroy(tex); rt.Release(); Object.Destroy(rt);
        }

        [UnityTest]
        public IEnumerator CaptureOpenMenu()
        {
            if (Application.isBatchMode) { Assert.Ignore("IMGUI does not render in -batchmode: run windowed (Docs/UI-CAPTURE.md)"); yield break; }
            UICaptureTests.SetGameView(1920, 1080);
            yield return new WaitForSecondsRealtime(0.3f);
            Cheats.AddMoney(1000);
            Assert.IsTrue(CheatMenu.I.Open());
            yield return new WaitForSecondsRealtime(0.3f);
            yield return new WaitForEndOfFrame();
            var tex = ScreenCapture.CaptureScreenshotAsTexture();
            File.WriteAllBytes(Path.Combine(ShotDir, "cheat_menu.png"), tex.EncodeToPNG());
            Object.Destroy(tex);
        }
    }
}
