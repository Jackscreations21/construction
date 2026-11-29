using System;
using UnityEngine;

namespace Groundbreak
{
    /// <summary>F1 cheat menu: an IMGUI window in the tablet's look (UISkin, same font scale), grouped and scrollable.
    /// Counts as a full-screen UI (Game.UIOpen, cursor free) and never opens over another one. Bootstraps itself.</summary>
    public class CheatMenu : MonoBehaviour
    {
        public static CheatMenu I;
        public const KeyCode Key = KeyCode.F1;
        public bool IsOpen { get; private set; }
        int _releaseFrame;
        Vector2 _scroll;
        string _message = "";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (I != null) return;
            var go = new GameObject("CheatMenu");
            DontDestroyOnLoad(go);
            go.AddComponent<CheatMenu>();
        }

        void Awake() { I = this; }
        void OnDestroy() { if (I == this) I = null; }

        void Update()
        {
            if (GInput.GetKeyDown(Key)) Toggle();
            else if (IsOpen && GInput.GetKeyDown(KeyCode.Escape)) Close();

            // Release UIOpen one frame after closing so the closing key/click isn't also seen by gameplay (same as the tablet).
            if (!IsOpen && _releaseFrame > 0 && Time.frameCount > _releaseFrame)
            {
                _releaseFrame = 0;
                Game.UIOpen = false;
                Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false;
            }
            if (IsOpen) { Game.UIOpen = true; Cursor.lockState = CursorLockMode.None; Cursor.visible = true; }

            Cheats.Tick();
        }

        /// <summary>The F1 key: closes the menu (unless typing in a text field) or opens it when no other full-screen UI is up.</summary>
        public void Toggle()
        {
            if (IsOpen) { if (GUIUtility.keyboardControl == 0) Close(); return; }
            Open();
        }

        /// <summary>Opens the menu; false (and nothing happens) while another full-screen UI holds Game.UIOpen.</summary>
        public bool Open()
        {
            if (IsOpen) return true;
            if (Game.UIOpen && _releaseFrame == 0) return false;
            IsOpen = true; _releaseFrame = 0; _message = "";
            Game.UIOpen = true;
            Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
            Sfx.Play("ui-open", Vector3.zero, 0.8f);
            return true;
        }

        public void Close()
        {
            if (!IsOpen) return;
            Sfx.Play("ui-close", Vector3.zero, 0.8f);
            IsOpen = false;
            _releaseFrame = Time.frameCount;
        }

        // ------------------------------------------------------------------ drawing

        GUIStyle _label, _header, _section, _button, _on, _toggle, _note, _msg;
        int _styleH;

        void EnsureStyles()
        {
            if (_label != null && _styleH == Screen.height) return;
            _styleH = Screen.height;
            int fs = Mathf.Max(12, Mathf.RoundToInt(Screen.height / 50f));   // same scale as the tablet
            _label = new GUIStyle(GUI.skin.label) { fontSize = fs, wordWrap = true };
            _label.normal.textColor = Color.white;
            _header = new GUIStyle(_label) { fontSize = Mathf.RoundToInt(fs * 1.3f), fontStyle = FontStyle.Bold, wordWrap = false };
            _section = new GUIStyle(_label) { fontSize = Mathf.RoundToInt(fs * 1.1f), fontStyle = FontStyle.Bold };
            _section.normal.textColor = UISkin.Accent;
            _section.margin = new RectOffset(4, 4, Mathf.RoundToInt(fs * 0.8f), 2);
            _button = new GUIStyle(GUI.skin.button) { fontSize = fs };
            _on = new GUIStyle(_button) { fontStyle = FontStyle.Bold };
            _on.normal.textColor = _on.hover.textColor = UISkin.Accent;
            _toggle = new GUIStyle(GUI.skin.toggle) { fontSize = fs };
            _note = new GUIStyle(_label) { fontSize = Mathf.Max(11, Mathf.RoundToInt(fs * 0.8f)) };
            _note.normal.textColor = new Color(0.68f, 0.72f, 0.78f);
            _msg = new GUIStyle(_label) { fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft };
            _msg.normal.textColor = new Color(1f, 0.86f, 0.62f);
        }

        void Do(Func<string> cheat)
        {
            try { _message = cheat(); }
            catch (Exception e) { _message = "Cheat failed: " + e.Message; Debug.LogException(e); }
        }

        bool Btn(string text, bool on = false, float width = 0f) =>
            width > 0f ? GUILayout.Button(text, on ? _on : _button, GUILayout.Width(width)) : GUILayout.Button(text, on ? _on : _button);

        void OnGUI()
        {
            if (!IsOpen) return;
            UISkin.Apply();
            GUI.depth = -5;
            EnsureStyles();
            if (Event.current.type == EventType.Repaint)
            {
                var prev = GUI.color; GUI.color = new Color(0, 0, 0, 0.45f);
                GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
                GUI.color = prev;
            }
            float w = Mathf.Min(Screen.width * 0.9f, Screen.height * 1.25f), h = Screen.height * 0.86f;
            var rect = new Rect(Mathf.Round((Screen.width - w) / 2f), Mathf.Round((Screen.height - h) / 2f), w, h);
            UISkin.Panel(rect, new Color(0.07f, 0.09f, 0.11f, 0.95f));
            if (Event.current.type == EventType.Repaint)
            {
                var prev = GUI.color; GUI.color = UISkin.Accent;
                GUI.DrawTexture(new Rect(rect.x + 14, rect.y + 6, rect.width - 28, 2), Texture2D.whiteTexture);
                GUI.color = prev;
            }

            float pad = 14f, headH = Mathf.Round(_header.fontSize * 2.1f);
            GUILayout.BeginArea(new Rect(rect.x + pad, rect.y + 12, rect.width - pad * 2, headH));
            GUILayout.BeginHorizontal();
            GUILayout.Label("Cheats", _header);
            GUILayout.Space(12);
            if (Cheats.CheatsUsed) GUILayout.Label("cheats used on this game", _note, GUILayout.ExpandWidth(false));
            GUILayout.FlexibleSpace();
            GUILayout.Label($"${Game.Wallet.Money:N0}   " + (GameClock.I != null ? GameClock.I.TimeLabel : ""), _header);
            GUILayout.Space(8);
            if (GUILayout.Button("Close (F1)", _button, GUILayout.Width(_button.fontSize * 7))) Close();
            GUILayout.EndHorizontal();
            GUILayout.EndArea();

            float msgH = string.IsNullOrEmpty(_message) ? 0f : _header.fontSize * 2f;
            float top = rect.y + 12 + headH + 4;
            var body = new Rect(rect.x + pad, top, rect.width - pad * 2, rect.yMax - top - pad - msgH);
            float cw = body.width - 24f;
            GUILayout.BeginArea(body);
            _scroll = GUILayout.BeginScrollView(_scroll, false, false, GUIStyle.none, GUI.skin.verticalScrollbar);
            GUILayout.BeginVertical(GUILayout.Width(cw));
            Sections(cw);
            GUILayout.EndVertical();
            GUILayout.EndScrollView();
            GUILayout.EndArea();

            if (msgH > 0f)
            {
                var mr = new Rect(rect.x + pad, rect.yMax - pad - msgH + 4, rect.width - pad * 2, msgH - 4);
                UISkin.Panel(mr, new Color(UISkin.Accent.r, UISkin.Accent.g, UISkin.Accent.b, 0.18f));
                GUI.Label(new Rect(mr.x + 12, mr.y, mr.width - 24, mr.height), _message, _msg);
            }
        }

        void Sections(float cw)
        {
            float fs = _label.fontSize;

            // ---- money
            GUILayout.Label("MONEY", _section);
            GUILayout.Label($"Cash ${Game.Wallet.Money:N0}   ·   loans {Finance.Loans.Count} (${Finance.TotalDebt:N0} owed)", _label);
            GUILayout.BeginHorizontal();
            foreach (int a in Cheats.MoneySteps) { int amt = a; if (Btn($"+${amt:N0}")) Do(() => Cheats.AddMoney(amt)); }
            if (Btn("Pay off all loans")) Do(Cheats.PayOffAllLoans);
            GUILayout.EndHorizontal();

            // ---- career
            GUILayout.Label("CAREER", _section);
            GUILayout.Label($"Mode {GameSettings.Mode}   ·   company stage {Company.Stage}   ·   reputation {Company.Reputation}/100", _label);
            GUILayout.BeginHorizontal();
            GUILayout.Label("Stage:", _label, GUILayout.Width(fs * 4.5f));
            foreach (CompanyStage s in Enum.GetValues(typeof(CompanyStage))) { var st = s; if (Btn(st.ToString(), Company.Stage == st)) Do(() => Cheats.SetStage(st)); }
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            if (Btn("Max reputation (100)")) Do(Cheats.MaxReputation);
            if (Btn("Unlock all blueprints + jobs")) Do(Cheats.UnlockEverything);
            GUILayout.EndHorizontal();
            GUILayout.Label("Blueprints, plans and job types unlock by stage and reputation; yard levels and vehicles only need money.", _note);

            // ---- time + weather
            GUILayout.Label("TIME, SEASON & WEATHER", _section);
            GUILayout.Label((GameClock.I != null ? GameClock.I.TimeLabel : "no clock") + "   ·   " + SeasonWeather.Summary + $"   ·   {SeasonWeather.SeasonName}", _label);
            GUILayout.BeginHorizontal();
            if (Btn("+1 hour")) Do(() => Cheats.SkipHours(1f));
            if (Btn("Next morning")) Do(Cheats.SkipToNextMorning);
            if (Btn("+1 day")) Do(() => Cheats.SkipHours(24f));
            if (Btn("+1 week")) Do(() => Cheats.SkipHours(24f * 7f));
            GUILayout.EndHorizontal();
            bool freeze = GUILayout.Toggle(Cheats.FreezeTime, "  Freeze time (clock stops; skips still work)", _toggle);
            if (freeze != Cheats.FreezeTime) { Cheats.FreezeTime = freeze; _message = freeze ? "Time frozen." : "Time running."; }
            GUILayout.BeginHorizontal();
            GUILayout.Label("Season:", _label, GUILayout.Width(fs * 4.5f));
            foreach (var s in Cheats.SeasonList) { var se = s; if (Btn(se.ToString(), SeasonWeather.Season == se)) Do(() => Cheats.SetSeason(se)); }
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            GUILayout.Label("Weather:", _label, GUILayout.Width(fs * 4.5f));
            if (GameSettings.IsCareer && Btn("Forecast", SeasonWeather.Override == null)) Do(() => Cheats.SetWeather(null));
            foreach (Sky k in Enum.GetValues(typeof(Sky))) { var sky = k; if (Btn(SkyName(sky), SeasonWeather.Today.Sky == sky && (SeasonWeather.Override != null || !GameSettings.IsCareer))) Do(() => Cheats.SetWeather(sky)); }
            GUILayout.EndHorizontal();
            GUILayout.Label(GameSettings.IsCareer ? "Career: season jumps the calendar forward; set weather lasts until midnight and is not saved."
                                                  : "Free Build: season and sky set the Free Build weather picker (saved).", _note);

            // ---- building
            GUILayout.Label("BUILDING", _section);
            bool free = GUILayout.Toggle(Cheats.FreeBuild, "  Free building (unlimited money, no fees or daily costs, trades need no stock)", _toggle);
            if (free != Cheats.FreeBuild) { Cheats.FreeBuild = free; _message = free ? "Free building on." : "Free building off."; }
            bool relaxed = GUILayout.Toggle(Cheats.Relaxed, "  Relaxed (no cure / dry waits, no tool wear, no rain damage)", _toggle);
            if (relaxed != Cheats.Relaxed) { Cheats.Relaxed = relaxed; _message = relaxed ? "Relaxed on." : "Relaxed off."; }
            GUILayout.BeginHorizontal();
            if (Btn("Fill site stock")) Do(() => Cheats.FillStock());
            if (Btn("Give all tools")) Do(Cheats.GiveAllTools);
            if (Btn("Cure all concrete")) Do(Cheats.CureConcrete);
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            GUI.enabled = Inspections.CurrentPhase.HasValue;
            if (Btn("Pass inspection: " + Inspections.CurrentPhaseLabel)) Do(Cheats.PassInspection);
            GUI.enabled = true;
            GUILayout.EndHorizontal();

            // ---- player
            GUILayout.Label("PLAYER", _section);
            bool fly = GUILayout.Toggle(Cheats.Fly, "  Fly / no-clip (WASD, Space up, C or Ctrl down, Shift fast)", _toggle);
            if (fly != Cheats.Fly) { Cheats.Fly = fly; _message = fly ? "Flying (no-clip)." : "Walking."; }
            bool fast = GUILayout.Toggle(Cheats.FastWalk, $"  Fast walk (x{Cheats.FastWalkFactor:0.#} speed)", _toggle);
            if (fast != Cheats.FastWalk) { Cheats.FastWalk = fast; _message = fast ? "Fast walk on." : "Fast walk off."; }
            GUILayout.BeginHorizontal();
            GUILayout.Label("Teleport:", _label, GUILayout.Width(fs * 4.5f));
            if (Btn("Job site")) Do(Cheats.TeleportJobSite);
            if (Btn("Yard")) Do(Cheats.TeleportYard);
            if (Btn("Home")) Do(Cheats.TeleportHome);
            GUILayout.EndHorizontal();
            GUILayout.Space(6);
            GUILayout.Label("Using any cheat marks this game \"cheats used\" (saved). Toggles are saved with the game.", _note);
        }

        static string SkyName(Sky s) => s == Sky.PartlyCloudy ? "Partly cloudy" : s.ToString();
    }
}
