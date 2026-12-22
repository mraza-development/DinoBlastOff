using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using TMPro;
using Unity.Collections;
using UnityEditor;
using UnityEditor.Media;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UI;
using Random = UnityEngine.Random;

// Editor tool. Menu: Dino Blast-Off > Trailer
// Plays the real game with a simple autopilot (it presses Space through the Input System, like a
// player) and saves the picture and sound as an MP4. Trailer/plan.json is the shot list.
// Game time moves exactly 1/60 s per saved frame, so the video is smooth however slow recording is.
public static class TrailerRecorder
{
    [Serializable] public class Press { public float at; public string button; }

    [Serializable] public class Shot
    {
        public string name;
        public int level = -1;             // -1 = the menu
        public int dino, upgrades, seed, best;
        public int shield, turbo;          // boosters for the run
        public float from, length = 3f;    // which part of the shot is kept, in seconds
        public string on = "";             // wait for this moment (ring, turbo, COMBO, close call, whirlwind, WON) ...
        public float before;               // ... and start the shot this many seconds before it
        public string caption = "", small = "";
        public float captionY = 210f, captionAt, captionFor;   // captionFor 0 = until the shot ends
        public bool logo, hideGameUi, fadeIn, fadeOut;
        public float[] stills = new float[0];   // moments saved as a PNG, for the store page
        public Press[] presses = new Press[0];

        [Header("Film look, see TrailerLook")]
        public bool film;                  // calm serif titles instead of the bouncing captions
        public int menuLevel = 9;          // which level is behind the menu
        public float runAt = 1.7f;         // when the autopilot starts the run-up
        public bool clumsy;                // the autopilot jumps badly and never uses the rocket
        public float speed = 1f, speedAfter;   // slow motion, and after the moment in "on"; 0 = the same
        public float sound = 1f;           // loudness of the game sounds
        public float bars, barsTo = -1f;   // black bars of a cinema picture, 0 to 1
        public float[] camFrom = new float[0], camTo = new float[0];
        public bool grade;
        public float saturation = 12f, contrast = 12f, exposure = 0.1f, blur;
        public string shadows = "808080", highlights = "808080";
        public int grass;
        public float grassFront = -20f;    // how near to the camera grass may grow (z)
        public bool clear;                 // take the plants and rocks away, for a free view
        public bool noRocket;              // before the story gives the dino its rocket
        public float leaves, leafSize = 0.4f, leafGlow;
        public string leafColour = "E8A33C";
    }

    [Serializable] public class Plan
    {
        public string output = "trailer.mp4";
        public int width = 1920, height = 1080, bitrateMbps = 16;
        public float music = 0.5f, musicFrom;
        public bool score;                 // use the music from TrailerScore
        public string[] only = new string[0];   // a try-out of a few shots
        public Shot[] shots;
    }

    static MediaEncoder encoder;

    // Also after an error: Windows keeps the file locked as long as it is open.
    static void CloseVideo()
    {
        encoder?.Dispose();
        encoder = null;
    }

    class Frame { public byte[] jpg; public float[] sound; }

    const string Folder = "Trailer", Pending = "TrailerPending", PlanFile = "TrailerPlan";
    const int Fps = 60;

    [MenuItem("Dino Blast-Off/Trailer/Record")]
    static void Record() => Record("plan.json");

    [MenuItem("Dino Blast-Off/Trailer/Record Cinematic")]
    static void RecordCinematic() => Record("plan_cinematic.json");

    static Plan ReadPlan() => JsonUtility.FromJson<Plan>(File.ReadAllText(Folder + "/" + SessionState.GetString(PlanFile, "plan.json")));

    static void Record(string file)
    {
        SessionState.SetString(PlanFile, file);
        var plan = ReadPlan();
        BackUpSave();
        SessionState.SetInt("TrailerView", GameViewSize());
        PlayModeWindow.SetCustomRenderingResolution((uint)plan.width, (uint)plan.height, "Trailer " + plan.width);
        SessionState.SetBool(Pending, true);
        EditorApplication.EnterPlaymode();
    }

    // If the whole Editor closed during a recording, the save is put back the next time it opens.
    [InitializeOnLoadMethod]
    static void RestoreAfterCrash() => EditorApplication.delayCall += () =>
    {
        if (!EditorApplication.isPlayingOrWillChangePlaymode && !SessionState.GetBool(Pending, false)) RestoreSave();
    };

    [InitializeOnLoadMethod]
    static void Hook() => EditorApplication.playModeStateChanged += change =>
    {
        if (change == PlayModeStateChange.EnteredEditMode) { CloseVideo(); RestoreSave(); }
        if (change != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(Pending, false)) return;
        SessionState.SetBool(Pending, false);
        var go = new GameObject("Trailer", typeof(Canvas), typeof(CanvasScaler));
        UnityEngine.Object.DontDestroyOnLoad(go);
        var scaler = go.GetComponent<CanvasScaler>();
        scaler.StartCoroutine(Run(go, scaler));   // any component can host a coroutine
    };

    // ---------- the player's own save ----------
    // The stored text is copied to a file before recording and put back when Play mode ends, also
    // when the recording stopped with an error. The file only exists in between.
    const string SaveKey = "DinoSave", Backup = Folder + "/save_backup.json";

    static void BackUpSave()
    {
        if (!File.Exists(Backup)) File.WriteAllText(Backup, PlayerPrefs.GetString(SaveKey, ""));
    }

    static void RestoreSave()
    {
        if (!File.Exists(Backup)) return;
        string json = File.ReadAllText(Backup);
        if (json == "") PlayerPrefs.DeleteKey(SaveKey); else PlayerPrefs.SetString(SaveKey, json);
        PlayerPrefs.Save();
        typeof(SaveSystem).GetField("data", BindingFlags.NonPublic | BindingFlags.Static).SetValue(null, null);
        if (PlayerPrefs.GetString(SaveKey, "") != json) { Debug.LogError("TRAILER could not restore the save. It is still in " + Backup); return; }
        File.Delete(Backup);
        GameViewSize(SessionState.GetInt("TrailerView", 0));
        Debug.Log("TRAILER save restored: " + json);
    }

    [MenuItem("Dino Blast-Off/Trailer/Show Stored Save")]
    static void ShowSave() => Debug.Log($"SAVE stored: '{PlayerPrefs.GetString(SaveKey, "")}' game view size {GameViewSize()}");

    // ---------- the recording ----------
    static IEnumerator Run(GameObject host, CanvasScaler scaler)
    {
        var plan = ReadPlan();
        // The Game view can need a moment to take the new size.
        for (int i = 0; i < 120 && (Screen.width != plan.width || Screen.height != plan.height); i++)
        {
            if (i % 30 == 0) PlayModeWindow.SetCustomRenderingResolution((uint)plan.width, (uint)plan.height, "Trailer " + plan.width);
            yield return null;
        }
        if (Screen.width != plan.width || Screen.height != plan.height)
        {
            Debug.LogError($"TRAILER done: nothing recorded, the Game view is {Screen.width}x{Screen.height}");
            EditorApplication.ExitPlaymode();
            yield break;
        }
        var overlay = new Overlay(host, scaler);
        var bot = new Bot();
        var look = new TrailerLook(host);
        // The music is mixed in at the end, so it runs on through every cut.
        var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(AssetBuilder.Root + "/Audio/Music/JoyfulJungleClimax.ogg");
        clip.LoadAudioData();
        var tune = new float[clip.samples * 2];          // the clip is stereo
        clip.GetData(tune, 0);
        double tuneStep = clip.frequency / (double)AudioSettings.outputSampleRate, tunePosition = plan.musicFrom * clip.frequency;
        if (clip.channels != 2) Debug.LogError("TRAILER the music must be stereo");
        float StartOf(string name) => plan.shots.TakeWhile(s => s.name != name).Sum(s => s.length);
        if (plan.score)
        {
            tune = TrailerScore.Make(AudioSettings.outputSampleRate, plan.shots.Sum(s => s.length) + 1f, StartOf);
            tuneStep = 1.0;
        }

        string folder = Folder + "/scout";
        Directory.CreateDirectory(folder);
        encoder = new MediaEncoder(Folder + "/" + plan.output,
            new VideoTrackEncoderAttributes(new H264EncoderAttributes { gopSize = 60, numConsecutiveBFrames = 2, profile = VideoEncodingProfile.H264High })
            {
                frameRate = new MediaRational(Fps), width = (uint)plan.width, height = (uint)plan.height, includeAlpha = false,
                targetBitRate = (uint)plan.bitrateMbps * 1000000
            },
            new AudioTrackAttributes { sampleRate = new MediaRational(AudioSettings.outputSampleRate), channelCount = 2, language = "en" });

        Application.runInBackground = true;
        var input = InputSystem.settings;
        var oldBehaviour = input.editorInputBehaviorInPlayMode;
        var oldFocus = input.backgroundBehavior;
        input.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        input.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
        Time.captureFramerate = Fps;
        float oldStep = Time.fixedDeltaTime;
        Time.fixedDeltaTime = 1f / Fps;           // one physics step per frame, as smooth as the video
        AudioRenderer.Start();
        AudioListener.volume = 0.7f;              // leaves room for the music
        var picture = new Texture2D(plan.width, plan.height, TextureFormat.RGBA32, false);
        var log = new System.Text.StringBuilder();
        int saved = 0;
        float peak = 0f;
        int clipped = 0;

        var track = new System.Collections.Generic.List<float>();   // the finished sound, for checking
        var kept = new System.Collections.Generic.List<Frame>();
        for (int n = 0, attempt = 0; n < plan.shots.Length; n++)
        {
            var shot = plan.shots[n];
            if (plan.only.Length > 0 && !plan.only.Contains(shot.name)) continue;
            if (plan.score) tunePosition = StartOf(shot.name) * (double)AudioSettings.outputSampleRate;
            string film = FilmFile(shot);
            if (plan.score && LoadFilm(film, kept)) goto titles;      // filmed in an earlier run
            int seed = shot.seed + attempt;
            Prepare(shot);
            typeof(GameManager).GetMethod("Reload", BindingFlags.NonPublic | BindingFlags.Static).Invoke(null, new object[] { shot.level });
            yield return null;
            yield return null;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = 30;         // gives the graphics chip a moment to rest
            Random.InitState(seed);
            AudioManager.Instance.StopMusic();
            var ui = UnityEngine.Object.FindAnyObjectByType<UIManager>();
            if (shot.hideGameUi) ui.GetComponent<Canvas>().enabled = false;
            ui.hud.GetComponent<HUD>().hintText.enabled = false;             // the trailer has its own captions
            bot.NewRun(log, shot);
            look.Begin(shot);
            float played = 0f, since = 0f;           // game time, and film time since the moment came
            log.AppendLine($"--- {n} {shot.name} level {shot.level + 1} dino {shot.dino} seed {seed}");

            // 1. Play. Frames are kept in memory. A shot that waits for a moment only remembers the
            //    last few seconds, until that moment comes.
            overlay.Hide();
            kept.Clear();
            int first = Mathf.RoundToInt(shot.from * Fps), wanted = Mathf.RoundToInt(shot.length * Fps), before = Mathf.RoundToInt(shot.before * Fps);
            bool waiting = shot.on != "", failed = false;
            for (int f = 0; kept.Count < wanted && !failed; f++)
            {
                foreach (var p in shot.presses)
                    if (Mathf.RoundToInt(p.at * Fps) == f)
                    {
                        Random.InitState(seed);       // the same seed gives the same spin every time
                        Find(ui, p.button).onClick.Invoke();
                    }
                // Full speed until the shot starts, then slow motion if the shot asks for it.
                float pace = f < first ? 1f : !waiting && shot.on != "" && shot.speedAfter > 0f ? shot.speedAfter : shot.speed;
                Time.timeScale = pace;
                bot.Play(played);
                if (shot.on == "") look.Move(kept.Count / (float)wanted, f / (float)Fps);
                else look.Move(waiting ? 0f : 1f - Mathf.Pow(1f - Mathf.Clamp01(since / (shot.length - shot.before)), 2f), f / (float)Fps);
                if (!waiting) since += 1f / Fps;
                played += pace / Fps;
                yield return new WaitForEndOfFrame();
                var frame = new Frame();
                using (var sound = new NativeArray<float>(AudioRenderer.GetSampleCountForCaptureFrame() * 2, Allocator.Temp))
                {
                    AudioRenderer.Render(sound);
                    frame.sound = sound.ToArray();
                }
                if (f < first) continue;
                Capture(picture);
                frame.jpg = picture.EncodeToJPG(96);
                kept.Add(frame);
                if (waiting && bot.Happened.Contains(shot.on) && kept.Count > before) waiting = false;
                else if (waiting && kept.Count > before) kept.RemoveAt(0);
                if (shot.on != "") failed = bot.Happened.Contains("HIT") && !waiting || bot.Happened.Contains("landed") && shot.on != "landed" || waiting && (bot.Happened.Contains("WON") || played > 45f);
            }
            if (failed)
            {
                if (++attempt < 8) { n--; continue; }
                Debug.LogError($"TRAILER shot {shot.name}: '{shot.on}' did not happen in 8 runs");
            }
            if (plan.score && !failed) SaveFilm(film, kept);
        titles:
            attempt = 0;
            Time.timeScale = 1f;
            System.Threading.Thread.Sleep(3000);         // a rest for the graphics chip
            foreach (var c in Camera.allCameras) c.enabled = false;   // the kept pictures cover everything anyway

            // 2. Show the kept frames again, now with the captions on top, and write them to the video.
            for (int f = 0; f < kept.Count; f++)
            {
                overlay.Film(kept[f].jpg);
                overlay.Show(shot, f / (float)Fps, shot.length);
                yield return new WaitForEndOfFrame();
                using (var unused = new NativeArray<float>(AudioRenderer.GetSampleCountForCaptureFrame() * 2, Allocator.Temp)) AudioRenderer.Render(unused);
                Capture(picture);
                float fade = shot.fadeOut ? Mathf.Clamp01((kept.Count - f) / (1.6f * Fps)) : 1f;
                var mix = kept[f].sound;
                for (int i = 0; i < mix.Length; i++)
                {
                    int at = (int)tunePosition % (tune.Length / 2);
                    mix[i] = (mix[i] * shot.sound + tune[at * 2 + i % 2] * plan.music) * (plan.score ? 1f : fade);
                    if (plan.score) mix[i] = (float)Math.Tanh(mix[i]);          // never harsher than the limit
                    if (i % 2 == 1) tunePosition += tuneStep;
                    peak = Mathf.Max(peak, Mathf.Abs(mix[i]));
                    if (Mathf.Abs(mix[i]) >= 0.999f) clipped++;
                }
                track.AddRange(mix);
                encoder.AddFrame(picture);
                using (var sound = new NativeArray<float>(mix, Allocator.Temp)) encoder.AddSamples(sound);
                if (shot.stills.Any(s => Mathf.RoundToInt(s * Fps) == f)) File.WriteAllBytes($"{Folder}/still_{shot.name}_{f}.png", picture.EncodeToPNG());
                if (f % 30 == 0) File.WriteAllBytes($"{folder}/{n:00}_{f / 6:0000}.jpg", picture.EncodeToJPG(80));
                saved++;
            }
        }
        CloseVideo();
        AudioRenderer.Stop();
        AudioListener.volume = 1f;
        bot.Remove();
        look.Remove();
        Time.captureFramerate = 0;
        Time.fixedDeltaTime = oldStep;
        input.editorInputBehaviorInPlayMode = oldBehaviour;
        input.backgroundBehavior = oldFocus;

        var bytes = new byte[track.Count * 4];
        Buffer.BlockCopy(track.ToArray(), 0, bytes, 0, bytes.Length);
        File.WriteAllBytes(folder + "/sound.raw", bytes);
        File.WriteAllText(Folder + "/log.txt", log.ToString());
        Debug.Log($"TRAILER done: {saved} frames, {saved / (float)Fps:0.0} s, loudest sample {peak:0.000}, {clipped} at the limit");
        EditorApplication.ExitPlaymode();
    }

    // ---------- filmed shots on disk ----------
    // Recording is heavy for a small graphics chip. Each shot is kept on disk, so after a crash, or when
    // only the titles change, the next recording films only what is missing. The file name contains a
    // number made from the settings that change the picture; other settings give another file.
    static string FilmFile(Shot shot)
    {
        var s = JsonUtility.FromJson<Shot>(JsonUtility.ToJson(shot));
        s.caption = s.small = ""; s.captionY = s.captionAt = s.captionFor = s.bars = s.barsTo = s.sound = 0f;
        s.fadeIn = s.fadeOut = s.logo = s.film = false; s.stills = new float[0];
        return $"{Folder}/shots/{shot.name}_{Hash128.Compute(JsonUtility.ToJson(s))}.film";
    }

    static void SaveFilm(string path, System.Collections.Generic.List<Frame> frames)
    {
        Directory.CreateDirectory(Folder + "/shots");
        using (var w = new BinaryWriter(File.Create(path + ".part")))
        {
            w.Write(frames.Count);
            foreach (var f in frames)
            {
                w.Write(f.jpg.Length); w.Write(f.jpg);
                w.Write(f.sound.Length);
                foreach (float x in f.sound) w.Write(x);
            }
        }
        File.Move(path + ".part", path);                 // the real name only when it is complete
    }

    static bool LoadFilm(string path, System.Collections.Generic.List<Frame> frames)
    {
        if (!File.Exists(path)) return false;
        frames.Clear();
        using (var r = new BinaryReader(File.OpenRead(path)))
            for (int i = r.ReadInt32(); i > 0; i--)
            {
                var f = new Frame { jpg = r.ReadBytes(r.ReadInt32()), sound = new float[r.ReadInt32()] };
                for (int k = 0; k < f.sound.Length; k++) f.sound[k] = r.ReadSingle();
                frames.Add(f);
            }
        return true;
    }

    // A made-up save for the shot, kept in memory.
    static void Prepare(Shot shot)
    {
        var s = SaveSystem.Data;
        s.coins = 1250;
        s.unlockedLevel = shot.menuLevel;
        s.stars = new[] { 3, 3, 2, 3, 3, 2, 3, 2, 3, 2 };
        s.ownedDinos = Enumerable.Repeat(true, 6).ToArray();
        s.currentDino = shot.dino;
        s.upgrades = Enumerable.Repeat(shot.upgrades, 4).ToArray();
        s.shieldBoosts = shot.shield; s.turboBoosts = shot.turbo; s.doubleBoosts = 0;
        s.lastSpinDay = s.lastAdSpinDay = s.lastGiftDay = 0;
        s.levelBest = Enumerable.Repeat((float)shot.best, SaveData.LevelCount).ToArray();
        s.bestHeight = 240f; s.bestDistance = 610f;
        s.music = 0.7f; s.sfx = 0.8f;
    }

    // "dailyScreen.spinButton" -> the field spinButton of the field dailyScreen of the UIManager.
    static Button Find(object from, string path)
    {
        foreach (var part in path.Split('.')) from = from.GetType().GetField(part).GetValue(from);
        return (Button)from;
    }

    static void Capture(Texture2D into)
    {
        var shot = ScreenCapture.CaptureScreenshotAsTexture();
        into.SetPixels32(shot.GetPixels32());
        into.Apply(false);
        UnityEngine.Object.Destroy(shot);
    }

    // Reads or sets which entry of the Game view's size list is chosen. Unity has no public way to do this.
    static int GameViewSize(int? set = null)
    {
        var type = typeof(Editor).Assembly.GetType("UnityEditor.GameView");
        var view = EditorWindow.GetWindow(type, false, null, false);
        var size = type.GetProperty("selectedSizeIndex", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
        if (set.HasValue) size.SetValue(view, set.Value);
        return (int)size.GetValue(view);
    }

    // Finds the tempo of the trailer music, so shots can be cut on the beat. The loudness jumps are
    // compared with themselves a little later; the delay where they agree best is one beat.
    [MenuItem("Dino Blast-Off/Trailer/Find Music Tempo")]
    static void FindTempo()
    {
        var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(AssetBuilder.Root + "/Audio/Music/JoyfulJungleClimax.ogg");
        clip.LoadAudioData();
        const int Rate = 200;                                          // loudness values per second
        int seconds = Mathf.Min(60, (int)clip.length), hop = clip.frequency / Rate, count = seconds * Rate;
        var data = new float[hop * count * clip.channels];
        clip.GetData(data, 0);
        var loud = new float[count];
        for (int i = 0; i < data.Length; i++) loud[i / (hop * clip.channels)] += data[i] * data[i];
        var jump = new float[count];
        for (int i = 1; i < count; i++) jump[i] = Mathf.Max(0f, Mathf.Sqrt(loud[i]) - Mathf.Sqrt(loud[i - 1]));

        float best = 0f; float beat = 0f;
        for (float bpm = 80f; bpm <= 180f; bpm += 0.25f)
        {
            float score = 0f, period = 60f / bpm * Rate;
            for (int k = 1; k <= 8; k++)
                for (int i = 0; i + k * period < count - 1; i++) score += jump[i] * jump[i + Mathf.RoundToInt(k * period)] / k;
            if (score > best) { best = score; beat = period / Rate; }
        }
        float offset = 0f; best = 0f;
        for (float o = 0f; o < beat; o += 1f / Rate)
        {
            float score = 0f;
            for (float x = o; x < seconds - 0.1f; x += beat) score += jump[Mathf.RoundToInt(x * Rate)];
            if (score > best) { best = score; offset = o; }
        }
        var profile = string.Join(" ", Enumerable.Range(0, seconds).Select(s => Mathf.Sqrt(loud.Skip(s * Rate).Take(Rate).Sum() / (Rate * hop * clip.channels)).ToString("0.00")));
        var spins = Enumerable.Range(1, 400).Where(s => { Random.InitState(s); return Random.Range(0, 100) >= 92; }).Take(12);
        Debug.Log("TEMPO seeds for a big spin: " + string.Join(", ", spins.Select(s => { Random.InitState(s); return s + "=" + (Random.Range(0, 100) >= 98 ? 500 : 150); })));
        Debug.Log($"TEMPO beat {beat:0.0000} s ({60f / beat:0.0} bpm), first beat {offset:0.000} s, clip {clip.length:0.0} s. Loudness per second: {profile}");
    }

    // ---------- captions, logo and fades ----------
    class Overlay
    {
        readonly TMP_Text caption, small;
        readonly RawImage film;
        readonly Canvas canvas;
        readonly Texture2D filmPicture = new Texture2D(2, 2);
        readonly Image logo, fade, topBar, bottomBar;
        readonly TMP_FontAsset playful, calm;

        public Overlay(GameObject host, CanvasScaler scaler)
        {
            AssetBuilder.MakeFont();
            canvas = host.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            film = Child("Film").gameObject.AddComponent<RawImage>();
            film.rectTransform.anchorMin = Vector2.zero;
            film.rectTransform.anchorMax = Vector2.one;
            film.rectTransform.sizeDelta = Vector2.zero;
            logo = Child("Logo").gameObject.AddComponent<Image>();
            logo.sprite = AssetBuilder.Icon("Logo");
            logo.preserveAspect = true;
            logo.rectTransform.sizeDelta = new Vector2(1240f, 620f);
            logo.rectTransform.anchoredPosition = new Vector2(0f, 110f);
            topBar = Child("TopBar").gameObject.AddComponent<Image>();
            bottomBar = Child("BottomBar").gameObject.AddComponent<Image>();
            topBar.color = bottomBar.color = Color.black;
            topBar.rectTransform.sizeDelta = bottomBar.rectTransform.sizeDelta = new Vector2(2000f, 400f);
            playful = AssetBuilder.Font;
            calm = TMP_FontAsset.CreateFontAsset("Palatino Linotype", "Regular", 90);
            calm.material.EnableKeyword("UNDERLAY_ON");       // a soft shadow, so titles can be read on a bright sky
            calm.material.SetColor("_UnderlayColor", new Color(0.12f, 0.04f, 0.04f, 0.75f));
            calm.material.SetFloat("_UnderlaySoftness", 0.7f);
            calm.material.SetFloat("_UnderlayDilate", 0.45f);
            caption = Words("Caption", 124f, Palette.Yellow);
            small = Words("Small", 54f, Palette.Cream);
            fade = Child("Fade").gameObject.AddComponent<Image>();
            fade.rectTransform.sizeDelta = new Vector2(4000f, 4000f);

            RectTransform Child(string name)
            {
                var r = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
                r.SetParent(host.transform, false);
                return r;
            }
            TMP_Text Words(string name, float size, Color colour)
            {
                var t = Child(name).gameObject.AddComponent<TextMeshProUGUI>();
                t.font = AssetBuilder.Font;
                t.fontSharedMaterial = AssetBuilder.OutlineFont;
                t.fontSize = size;
                t.color = colour;
                t.alignment = TextAlignmentOptions.Center;
                t.rectTransform.sizeDelta = new Vector2(1800f, 200f);
                return t;
            }
        }

        public void Hide() => canvas.enabled = false;

        public void Film(byte[] jpg)
        {
            canvas.enabled = true;
            filmPicture.LoadImage(jpg);
            film.texture = filmPicture;
        }

        public void Show(Shot shot, float t, float length)
        {
            float open = Mathf.Lerp(shot.bars, shot.barsTo < 0f ? shot.bars : shot.barsTo, Mathf.SmoothStep(0f, 1f, t / 0.9f));
            topBar.rectTransform.anchoredPosition = new Vector2(0f, 540f + 200f - open * 138f);      // 138 = a 2.39 : 1 picture
            bottomBar.rectTransform.anchoredPosition = -topBar.rectTransform.anchoredPosition;
            if (shot.film) { ShowFilm(shot, t, length); return; }
            Style(caption, playful, AssetBuilder.OutlineFont, 124f, Palette.Yellow, 0f);
            Style(small, playful, AssetBuilder.OutlineFont, 54f, Palette.Cream, 0f);
            bool over = shot.captionFor > 0f && t > shot.captionAt + shot.captionFor;
            caption.text = over ? "" : shot.caption;
            small.text = shot.small;
            float pop = Pop(t - shot.captionAt);
            caption.transform.localScale = Vector3.one * pop;
            small.transform.localScale = Vector3.one * Pop(t - shot.captionAt - 0.2f);
            caption.rectTransform.anchoredPosition = new Vector2(0f, shot.captionY - 540f);
            small.rectTransform.anchoredPosition = new Vector2(0f, shot.captionY - 540f - 100f);
            logo.enabled = shot.logo;
            logo.rectTransform.anchoredPosition = new Vector2(0f, 110f);
            logo.transform.localScale = Vector3.one * Pop(t);
            float dark = 0f;
            if (shot.fadeIn) dark = 1f - t / 0.5f;
            if (shot.fadeOut) dark = Mathf.Max(dark, 1f - (length - t) / 0.8f);
            fade.color = new Color(0.1f, 0.05f, 0.05f, Mathf.Clamp01(dark));
        }

        static void Style(TMP_Text text, TMP_FontAsset font, Material material, float size, Color colour, float spacing)
        {
            text.font = font; text.fontSharedMaterial = material; text.fontSize = size; text.color = colour; text.characterSpacing = spacing;
        }

        // Titles that fade in and slowly drift apart, a logo that fades in, and black at the start and end.
        void ShowFilm(Shot shot, float t, float length)
        {
            float end = shot.captionFor > 0f ? shot.captionAt + shot.captionFor : length + 9f;
            float seen(float from) => Mathf.SmoothStep(0f, 1f, Mathf.Min((t - from) / 0.6f, (end - t) / 0.4f));
            var cream = new Color(1f, 0.96f, 0.88f, seen(shot.captionAt));
            Style(caption, calm, calm.material, 66f, cream, 14f + (t - shot.captionAt) * 2.2f);
            cream.a = seen(shot.captionAt + 0.8f);
            Style(small, calm, calm.material, 48f, cream, 10f);
            caption.text = shot.caption; small.text = shot.small;
            caption.transform.localScale = small.transform.localScale = Vector3.one;
            caption.rectTransform.anchoredPosition = new Vector2(0f, shot.captionY - 540f);
            small.rectTransform.anchoredPosition = new Vector2(0f, shot.captionY - 540f - 80f);
            logo.enabled = shot.logo;
            logo.color = new Color(1f, 1f, 1f, Mathf.SmoothStep(0f, 1f, (t - 0.5f) / 0.8f));
            logo.transform.localScale = Vector3.one * (0.66f + t * 0.01f);       // above the walking dino
            logo.rectTransform.anchoredPosition = new Vector2(0f, 150f);
            float dark = 0f;
            if (shot.fadeIn) dark = 1f - t / 1.6f;
            if (shot.fadeOut) dark = Mathf.Max(dark, 1f - (length - t) / 0.7f);
            fade.color = new Color(0f, 0f, 0f, Mathf.Clamp01(dark));
        }

        // 0 to 1 in a quarter of a second, going a little too far on the way.
        static float Pop(float t)
        {
            float x = Mathf.Clamp01(t / 0.26f) - 1f;
            return t <= 0f ? 0f : 1f + 2.7f * x * x * x + 1.7f * x * x;
        }
    }

    // ---------- the autopilot ----------
    // Sees what a player sees and has one button. It waits for the green part of the timing bar, then
    // holds or lets go so that Rexy meets the next fruit, ring or coin, and steers past hazards.
    class Bot
    {
        Shot shot;
        readonly Keyboard keyboard = InputSystem.AddDevice<Keyboard>("TrailerBot");
        RexyController rexy;
        System.Text.StringBuilder log;
        SaveData save;
        int hits, coins, combos, rings, powers;
        bool wasEnded, wasWindy;
        RexyController.State state;

        public readonly System.Collections.Generic.HashSet<string> Happened = new System.Collections.Generic.HashSet<string>();   // in this frame

        public void NewRun(System.Text.StringBuilder to, Shot next)
        {
            shot = next;
            state = RexyController.State.Ready;
            log = to;
            rexy = UnityEngine.Object.FindAnyObjectByType<RexyController>();
            save = SaveSystem.Data;
            save.stats = new int[9];
            hits = coins = combos = rings = powers = 0;
            wasEnded = false;
            Space(false);
        }

        public void Remove() => InputSystem.RemoveDevice(keyboard);

        void Space(bool down) => InputSystem.QueueStateEvent(keyboard, down ? new KeyboardState(Key.Space) : new KeyboardState());

        public void Play(float t)
        {
            Happened.Clear();
            if (GameManager.State != GameState.Playing && !(GameManager.State == GameState.Won || GameManager.State == GameState.Lost)) return;
            switch (rexy.Current)
            {
                case RexyController.State.Walking:
                case RexyController.State.Ready:
                    Space(t >= shot.runAt && Mathf.RoundToInt(t * Fps) % 10 < 5);
                    break;
                case RexyController.State.Running:
                    // The needle is drawn at x = 0 in the middle of the bar. Late in the run-up is more exciting.
                    float needle = rexy.timingBar.needle.anchoredPosition.x / (rexy.timingBar.barWidth / 2f);
                    Space(!shot.clumsy && rexy.transform.position.x > 22f && Mathf.Abs(needle) < 0.08f);
                    break;
                case RexyController.State.Flying:
                    Space(!shot.clumsy && WantsThrust());
                    break;
                default: Space(false); break;
            }
            Note(t);
        }

        bool WantsThrust()
        {
            Vector3 me = rexy.transform.position;
            float vy = rexy.Velocity.y, speed = rexy.Config.runSpeed;
            float goal = me.y + 12f, best = 0f, ahead = 1f;
            foreach (var p in UnityEngine.Object.FindObjectsByType<Pickup>(FindObjectsInactive.Exclude))
            {
                float dx = p.transform.position.x - me.x, dy = p.transform.position.y - me.y;
                if (dx < 0.5f || dx > 26f || Mathf.Abs(dy) > dx * 1.3f + 4f) continue;
                float worth = p.kind == Pickup.Kind.Ring ? 9f : p.kind == Pickup.Kind.Turbo ? 12f : p.kind == Pickup.Kind.Shield ? 7f : p.kind == Pickup.Kind.Coin ? 2.5f : 4f;
                if (p.kind == Pickup.Kind.Fruit && rexy.ComboCount > 0 && p.fruitIndex == rexy.ComboColour) worth *= 2.2f;
                worth *= 1f + Mathf.Clamp(dy, -6f, 10f) * 0.05f;       // higher is better
                worth /= 6f + dx;
                if (worth > best) { best = worth; goal = p.transform.position.y; ahead = dx / speed; }
            }
            foreach (var h in UnityEngine.Object.FindObjectsByType<Hazard>(FindObjectsInactive.Exclude))
            {
                float gone = h.transform.position.x - me.x, when = gone / (speed - h.speed.x);
                if (gone < -1f || when > 1.3f) continue;
                float there = h.transform.position.y + h.speed.y * when, room = h.kind == Hazard.Kind.Whirlwind ? 7f : 3.5f;
                float mine = me.y + vy * when;
                if (Mathf.Abs(mine - there) > room) continue;
                goal = there + (mine >= there ? room : -room);
                ahead = Mathf.Max(when, 0.1f);
            }
            if (rexy.Fuel <= 0f) return true;                          // open the wings
            // Where he would be if he let go now, compared with where he wants to be.
            float coast = me.y + vy * ahead - 0.5f * rexy.Config.gravity * ahead * ahead;
            return coast < goal;
        }

        // The list of moments, for choosing which part of a shot to keep.
        void Note(float t)
        {
            bool windy = UnityEngine.Object.FindObjectsByType<Hazard>(FindObjectsInactive.Exclude).Any(h => h.kind == Hazard.Kind.Whirlwind && Vector2.Distance(h.transform.position, rexy.transform.position) < 10f);
            if (windy && !wasWindy) Say("whirlwind");
            wasWindy = windy;
            if (rexy.Current != state)
            {
                state = rexy.Current;
                if (state == RexyController.State.Running) Say("run");
                if (state == RexyController.State.Flying) Say("jump");
            }
            if (rexy.Hits != hits) { hits = rexy.Hits; Say("HIT"); }
            if (rexy.Coins >= coins + 3) Say("close call");
            coins = rexy.Coins;
            if (save.stats[(int)Stat.Combos] != combos) { combos = save.stats[(int)Stat.Combos]; Say("COMBO"); }
            if (save.stats[(int)Stat.Rings] != rings) { rings = save.stats[(int)Stat.Rings]; Say("ring"); }
            if (save.stats[(int)Stat.Powers] != powers) { powers = save.stats[(int)Stat.Powers]; Say(rexy.IsTurbo ? "turbo" : "shield"); }
            if (rexy.Current == RexyController.State.Ended && !wasEnded) { wasEnded = true; Say(GameManager.State == GameState.Won ? "WON" : "landed"); }

            void Say(string what)
            {
                Happened.Add(what);
                log.AppendLine($"{t,6:0.00}  {what,-10} height {rexy.Height:0}  fuel {rexy.Fuel:0.0}  coins {rexy.Coins}");
            }
        }
    }
}