using System.Collections.Generic;
using Sandwright.Sim;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
#endif

namespace Sandwright.View
{
    public sealed class LotComposer : MonoBehaviour
    {
        public GameSession Session;
        public string BagReadout = "";
        public string MoneyReadout = "";

        const float World = 40f;
        SandMeshBuffer _buffer;
        readonly List<Vector3> _verts = new List<Vector3>(4096);
        readonly List<Color32> _colors = new List<Color32>(4096);
        readonly List<int> _tris = new List<int>(8192);
        Mesh[] _meshes;
        MeshCollider[] _colliders;
        bool[] _built;
        int _cursor;
        float _colliderTimer;
        float _saveTimer;
        bool _high = true;
        bool _digHeld;
        bool _sprintHeld;
        Vector2 _move;
        float _yaw;
        float _pitch = 12f;
        CharacterController _body;
        Transform _cam;
        ParticleSystem _grains;
        AudioSource _digAudio;
        AudioSource _oneShot;
        AudioClip _digClip;
        AudioClip _sellClip;
        AudioClip _tickClip;
        Light _sun;
        Text _bagText;
        Text _moneyText;
        Text _speedText;
        Text _promptText;
        Text _journalText;
        GameObject _journal;
        GameObject _shop;
        GameObject _pause;
        Text _shopText;
        bool _nearTick;
        Font _font;

        public void DebugDig(float seconds)
        {
            if (Session == null) return;
            Session.DigWorld(Session.PosX + 1.1f, Session.PosZ, seconds);
            RefreshHud();
        }

        void Awake()
        {
            Screen.autorotateToPortrait = false;
            Screen.autorotateToPortraitUpsideDown = false;
            Screen.autorotateToLandscapeLeft = true;
            Screen.autorotateToLandscapeRight = true;
            Screen.orientation = ScreenOrientation.LandscapeLeft;
            int memory = SystemInfo.systemMemorySize;
            if (memory <= 0) memory = 4000;
            _high = FrameBudget.SsaoForMemory(memory);
            int grid = FrameBudget.GridForMemory(memory);
            Session = new GameSession(grid, World);
            TryLoad();
            _buffer = new SandMeshBuffer();
            BuildLook();
            BuildPlayer();
            BuildProps();
            BuildHud();
            BuildAudio();
            _meshes = new Mesh[Session.Sand.ChunkCount * Session.Sand.ChunkCount];
            _colliders = new MeshCollider[_meshes.Length];
            _built = new bool[_meshes.Length];
        }

        void BuildLook()
        {
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = _high ? 0.018f : 0.028f;
            RenderSettings.fogColor = new Color(0.86f, 0.62f, 0.38f);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.55f, 0.72f, 0.9f);
            RenderSettings.ambientEquatorColor = new Color(0.95f, 0.72f, 0.42f);
            RenderSettings.ambientGroundColor = new Color(0.45f, 0.28f, 0.16f);
            var sunGo = new GameObject("Sun");
            _sun = sunGo.AddComponent<Light>();
            var sun = _sun;
            sun.type = LightType.Directional;
            sun.color = new Color(1f, 0.9f, 0.72f);
            sun.intensity = 1.25f;
            sun.shadows = _high ? LightShadows.Soft : LightShadows.None;
            sunGo.transform.rotation = Quaternion.Euler(48f, -32f, 0f);
            Camera cam = Camera.main;
            if (cam == null)
            {
                var camGo = new GameObject("Main Camera");
                camGo.tag = "MainCamera";
                cam = camGo.AddComponent<Camera>();
                camGo.AddComponent<AudioListener>();
            }
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.45f, 0.68f, 0.9f);
            cam.farClipPlane = 180f;
            cam.nearClipPlane = 0.08f;
            _cam = cam.transform;
        }

        void BuildPlayer()
        {
            var player = new GameObject("Digger");
            player.transform.SetParent(transform, false);
            _body = player.AddComponent<CharacterController>();
            _body.height = 1.7f;
            _body.radius = 0.32f;
            _body.center = new Vector3(0f, 0.9f, 0f);
            _body.stepOffset = 0.3f;
            float floor = Session.Sand.Sample(Session.PosX, Session.PosZ);
            player.transform.position = new Vector3(Session.PosX, floor, Session.PosZ);
            if (_cam != null) _cam.SetParent(player.transform, false);
            _cam.localPosition = new Vector3(0f, 1.62f, 0f);
            _yaw = Session.Yaw;
        }

        void BuildProps()
        {
            var sand = Shader.Find("Sandwright/Sand");
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            if (lit == null) lit = Shader.Find("Standard");
            Material dune = sand != null ? new Material(sand) : new Material(lit);
            for (int i = 0; i < 10; i++)
            {
                float a = i / 10f * Mathf.PI * 2f;
                var ball = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                ball.name = "FarDune";
                ball.transform.SetParent(transform, false);
                ball.transform.position = new Vector3(Mathf.Cos(a) * 28f + 20f, 1.2f, Mathf.Sin(a) * 28f + 20f);
                ball.transform.localScale = new Vector3(14f, 5f, 14f);
                ball.GetComponent<Renderer>().sharedMaterial = dune;
                Destroy(ball.GetComponent<Collider>());
            }
            Material wood = new Material(lit);
            wood.color = new Color(0.45f, 0.28f, 0.14f);
            Material leaf = new Material(lit);
            leaf.color = new Color(0.16f, 0.42f, 0.2f);
            Material metal = new Material(lit);
            metal.color = new Color(0.72f, 0.38f, 0.16f);
            Material asphalt = new Material(lit);
            asphalt.color = new Color(0.22f, 0.23f, 0.25f);
            for (int i = 0; i < 16; i++)
            {
                Post(wood, new Vector3(1.2f, 0.4f, 2f + i * 2.3f));
                Post(wood, new Vector3(38.5f, 0.4f, 2f + i * 2.3f));
                Post(wood, new Vector3(2f + i * 2.3f, 0.4f, 1.2f));
                Post(wood, new Vector3(2f + i * 2.3f, 0.4f, 38.5f));
            }
            Palm(wood, leaf, new Vector3(8f, 0f, 30f));
            Palm(wood, leaf, new Vector3(30f, 0f, 28f));
            Palm(wood, leaf, new Vector3(24f, 0f, 14f));
            Lamp(metal, new Vector3(14f, 0f, 10f));
            Lamp(metal, new Vector3(26f, 0f, 18f));
            Booth(metal, asphalt, "Depot", new Vector3(GameSession.DepotX, 0f, GameSession.DepotZ));
            Booth(metal, asphalt, "Supply", new Vector3(GameSession.ShopX, 0f, GameSession.ShopZ));
            var grains = new GameObject("Grains");
            grains.transform.SetParent(_cam, false);
            grains.transform.localPosition = new Vector3(0f, -0.2f, 0.8f);
            _grains = grains.AddComponent<ParticleSystem>();
            var main = _grains.main;
            main.startLifetime = 0.35f;
            main.startSpeed = 1.4f;
            main.startSize = 0.05f;
            main.startColor = new Color(0.9f, 0.7f, 0.4f);
            main.maxParticles = _high ? 48 : 0;
            var emission = _grains.emission;
            emission.rateOverTime = 0f;
            if (!_high) _grains.gameObject.SetActive(false);
        }

        static void Post(Material mat, Vector3 at)
        {
            var post = GameObject.CreatePrimitive(PrimitiveType.Cube);
            post.name = "Fence";
            post.transform.position = at + new Vector3(0f, 0.7f, 0f);
            post.transform.localScale = new Vector3(0.12f, 1.5f, 0.12f);
            post.GetComponent<Renderer>().sharedMaterial = mat;
        }

        static void Palm(Material trunk, Material leaf, Vector3 at)
        {
            var stem = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            stem.name = "Palm";
            stem.transform.position = at + new Vector3(0f, 2.2f, 0f);
            stem.transform.localScale = new Vector3(0.28f, 2.2f, 0.28f);
            stem.GetComponent<Renderer>().sharedMaterial = trunk;
            var crown = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            crown.transform.position = at + new Vector3(0f, 4.6f, 0f);
            crown.transform.localScale = new Vector3(2.4f, 1.1f, 2.4f);
            crown.GetComponent<Renderer>().sharedMaterial = leaf;
            Object.Destroy(crown.GetComponent<Collider>());
        }

        static void Lamp(Material mat, Vector3 at)
        {
            var pole = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            pole.name = "Lamp";
            pole.transform.position = at + new Vector3(0f, 2.4f, 0f);
            pole.transform.localScale = new Vector3(0.12f, 2.4f, 0.12f);
            pole.GetComponent<Renderer>().sharedMaterial = mat;
            var bulb = new GameObject("Bulb");
            bulb.transform.position = at + new Vector3(0f, 4.9f, 0f);
            var light = bulb.AddComponent<Light>();
            light.type = LightType.Point;
            light.range = 8f;
            light.intensity = 1.4f;
            light.color = new Color(1f, 0.82f, 0.55f);
        }

        static void Booth(Material trim, Material body, string title, Vector3 at)
        {
            var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = title;
            box.transform.position = at + new Vector3(0f, 1.1f, 0f);
            box.transform.localScale = new Vector3(1.8f, 2.2f, 1.4f);
            box.GetComponent<Renderer>().sharedMaterial = body;
        }

        void BuildHud()
        {
            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (_font == null) _font = Resources.GetBuiltinResource<Font>("Arial.ttf");
            var canvasGo = new GameObject("HUD");
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();
            if (FindAnyObjectByType<EventSystem>() == null)
            {
                var es = new GameObject("EventSystem");
                es.AddComponent<EventSystem>();
#if ENABLE_INPUT_SYSTEM
                es.AddComponent<InputSystemUIInputModule>();
#else
                es.AddComponent<StandaloneInputModule>();
#endif
            }
            _bagText = Label(canvasGo.transform, "Bag", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(24f, -24f), new Vector2(420f, 36f), 28);
            _moneyText = Label(canvasGo.transform, "Money", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(24f, -64f), new Vector2(420f, 36f), 28);
            _speedText = Label(canvasGo.transform, "Speed", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-200f, -24f), new Vector2(400f, 36f), 24);
            _promptText = Label(canvasGo.transform, "Prompt", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-220f, 150f), new Vector2(440f, 40f), 24);
            var stick = new GameObject("Stick");
            stick.transform.SetParent(canvasGo.transform, false);
            var stickRect = stick.AddComponent<RectTransform>();
            stickRect.anchorMin = new Vector2(0f, 0f);
            stickRect.anchorMax = new Vector2(0f, 0f);
            stickRect.pivot = new Vector2(0f, 0f);
            stickRect.anchoredPosition = new Vector2(48f, 48f);
            stickRect.sizeDelta = new Vector2(180f, 180f);
            var stickImg = stick.AddComponent<Image>();
            stickImg.color = new Color(1f, 1f, 1f, 0.18f);
            var stickDrag = stick.AddComponent<StickPad>();
            stickDrag.Target = this;
            HoldButton(canvasGo.transform, "Dig", new Vector2(1f, 0f), new Vector2(-48f, 48f), new Vector2(140f, 140f), "DIG", true);
            HoldButton(canvasGo.transform, "Sprint", new Vector2(1f, 0f), new Vector2(-200f, 200f), new Vector2(100f, 100f), "RUN", false);
            var burst = Button(canvasGo.transform, "Burst", new Vector2(1f, 0.5f), new Vector2(-36f, 0f), new Vector2(120f, 64f), "BURST");
            burst.onClick.AddListener(delegate { Session.TryBurst(); });
            var journalBtn = Button(canvasGo.transform, "JournalButton", new Vector2(0f, 1f), new Vector2(24f, -110f), new Vector2(140f, 56f), "NOTES");
            journalBtn.onClick.AddListener(ToggleJournal);
            var pauseBtn = Button(canvasGo.transform, "PauseButton", new Vector2(1f, 1f), new Vector2(-24f, -24f), new Vector2(72f, 56f), "II");
            pauseBtn.onClick.AddListener(TogglePause);
            var act = Button(canvasGo.transform, "Act", new Vector2(0.5f, 0f), new Vector2(0f, 48f), new Vector2(240f, 64f), "USE");
            act.onClick.AddListener(Interact);
            _journal = Panel(canvasGo.transform, "Journal");
            _journalText = Label(_journal.transform, "Body", Vector2.zero, Vector2.one, new Vector2(24f, 24f), new Vector2(-48f, -48f), 22);
            _journalText.alignment = TextAnchor.UpperLeft;
            _journal.SetActive(false);
            _shop = Panel(canvasGo.transform, "Shop");
            _shopText = Label(_shop.transform, "ShopBody", Vector2.zero, Vector2.one, new Vector2(24f, 80f), new Vector2(-48f, -100f), 22);
            _shopText.alignment = TextAnchor.UpperLeft;
            var buyMotor = Button(_shop.transform, "BuyMotor", new Vector2(0f, 0f), new Vector2(24f, 24f), new Vector2(200f, 48f), "MOTOR");
            buyMotor.onClick.AddListener(delegate { Session.BuyUpgrade(UpgradeLine.Motor); RefreshHud(); });
            var buyNozzle = Button(_shop.transform, "BuyNozzle", new Vector2(0f, 0f), new Vector2(240f, 24f), new Vector2(200f, 48f), "NOZZLE");
            buyNozzle.onClick.AddListener(delegate { Session.BuyUpgrade(UpgradeLine.Nozzle); RefreshHud(); });
            var buyBag = Button(_shop.transform, "BuyBag", new Vector2(0f, 0f), new Vector2(456f, 24f), new Vector2(200f, 48f), "BAG");
            buyBag.onClick.AddListener(delegate { Session.BuyUpgrade(UpgradeLine.Bag); RefreshHud(); });
            var buyPrice = Button(_shop.transform, "BuyPrice", new Vector2(1f, 0f), new Vector2(-220f, 24f), new Vector2(180f, 48f), "PRICE");
            buyPrice.onClick.AddListener(delegate { Session.BuyUpgrade(UpgradeLine.Buyer); RefreshHud(); });
            _shop.SetActive(false);
            _pause = Panel(canvasGo.transform, "Pause");
            Label(_pause.transform, "PauseLabel", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-200f, 40f), new Vector2(400f, 80f), 36).text = "Paused";
            var low = Button(_pause.transform, "Low", new Vector2(0.5f, 0.5f), new Vector2(-220f, -40f), new Vector2(200f, 56f), "LOW");
            low.onClick.AddListener(delegate { SetQuality(false); });
            var high = Button(_pause.transform, "High", new Vector2(0.5f, 0.5f), new Vector2(20f, -40f), new Vector2(200f, 56f), "HIGH");
            high.onClick.AddListener(delegate { SetQuality(true); });
            _pause.SetActive(false);
            ApplySafeArea(canvasGo.GetComponent<RectTransform>());
            RefreshHud();
        }

        void ApplySafeArea(RectTransform root)
        {
            Rect safe = Screen.safeArea;
            if (Screen.width <= 0 || Screen.height <= 0) return;
            var anchorMin = new Vector2(safe.xMin / Screen.width, safe.yMin / Screen.height);
            var anchorMax = new Vector2(safe.xMax / Screen.width, safe.yMax / Screen.height);
            var pad = new GameObject("Safe");
            pad.transform.SetParent(root, false);
            var rect = pad.AddComponent<RectTransform>();
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        Text Label(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 pos, Vector2 size, int font)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rect = go.AddComponent<RectTransform>();
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.pivot = anchorMin;
            rect.anchoredPosition = pos;
            rect.sizeDelta = size;
            var text = go.AddComponent<Text>();
            text.font = _font;
            text.fontSize = font;
            text.color = new Color(1f, 0.95f, 0.86f);
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            return text;
        }

        Button Button(Transform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size, string title)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rect = go.AddComponent<RectTransform>();
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = anchor.x > 0.9f ? new Vector2(1f, anchor.y) : new Vector2(0f, anchor.y);
            if (anchor.x > 0.4f && anchor.x < 0.6f) rect.pivot = new Vector2(0.5f, anchor.y);
            rect.anchoredPosition = pos;
            rect.sizeDelta = size;
            var image = go.AddComponent<Image>();
            image.color = new Color(0.35f, 0.18f, 0.08f, 0.86f);
            var button = go.AddComponent<Button>();
            var label = Label(go.transform, "Label", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, 22);
            label.alignment = TextAnchor.MiddleCenter;
            label.text = title;
            var labelRect = label.rectTransform;
            labelRect.offsetMin = Vector2.zero;
            labelRect.offsetMax = Vector2.zero;
            return button;
        }

        void HoldButton(Transform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size, string title, bool dig)
        {
            Button button = Button(parent, name, anchor, pos, size, title);
            var hold = button.gameObject.AddComponent<HoldPad>();
            hold.Dig = dig;
            hold.Target = this;
        }

        GameObject Panel(Transform parent, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rect = go.AddComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.08f, 0.08f);
            rect.anchorMax = new Vector2(0.92f, 0.92f);
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            var image = go.AddComponent<Image>();
            image.color = new Color(0.12f, 0.07f, 0.04f, 0.92f);
            return go;
        }

        void BuildAudio()
        {
            _digClip = Tone("dig", 4410, 90f, true);
            _sellClip = Tone("sell", 8820, 520f, false);
            _tickClip = Tone("tick", 2205, 880f, false);
            _digAudio = gameObject.AddComponent<AudioSource>();
            _digAudio.clip = _digClip;
            _digAudio.loop = true;
            _digAudio.volume = 0.22f;
            _oneShot = gameObject.AddComponent<AudioSource>();
            _oneShot.volume = 0.45f;
        }

        static AudioClip Tone(string name, int samples, float freq, bool noise)
        {
            var clip = AudioClip.Create(name, samples, 1, 44100, false);
            var data = new float[samples];
            float phase = 0f;
            for (int i = 0; i < samples; i++)
            {
                phase += freq / 44100f;
                float wave = Mathf.Sin(phase * Mathf.PI * 2f);
                if (noise) wave = wave * 0.35f + (Hash(i) - 0.5f) * 0.4f;
                float env = 1f - (i / (float)samples);
                data[i] = wave * env * 0.4f;
            }
            clip.SetData(data, 0);
            return clip;
        }

        static float Hash(int i)
        {
            int n = i * 1103515245 + 12345;
            return ((n >> 16) & 32767) / 32767f;
        }

        public void SetMove(Vector2 axes) { _move = axes; }
        public void SetDig(bool held) { _digHeld = held; }
        public void SetSprint(bool held) { _sprintHeld = held; }

        void Update()
        {
            ReadPointers();
            float dt = Time.deltaTime;
            if (!Session.Paused)
            {
                Session.Tick(dt, _sprintHeld, _move.x, _move.y);
                if (_digHeld)
                {
                    Vector3 aim = _cam.position + _cam.forward * 2.2f;
                    Session.DigWorld(aim.x, aim.z, dt);
                    if (!_digAudio.isPlaying) _digAudio.Play();
                    if (_grains != null && _grains.gameObject.activeSelf)
                    {
                        var emission = _grains.emission;
                        emission.rateOverTime = 28f;
                    }
                }
                else
                {
                    if (_digAudio.isPlaying) _digAudio.Stop();
                    if (_grains != null)
                    {
                        var emission = _grains.emission;
                        emission.rateOverTime = 0f;
                    }
                }
                SnapBody();
                SenseTick();
            }
            RebuildSome();
            _colliderTimer += dt;
            if (_colliderTimer > 0.1f)
            {
                _colliderTimer = 0f;
                RefreshColliderUnderFeet();
            }
            _saveTimer += Time.unscaledDeltaTime;
            if (_saveTimer > 30f)
            {
                _saveTimer = 0f;
                SaveNow();
            }
            RefreshHud();
        }

        void ReadPointers()
        {
#if ENABLE_INPUT_SYSTEM
            var mouse = Mouse.current;
            if (mouse != null && mouse.rightButton.isPressed)
            {
                Vector2 d = mouse.delta.ReadValue();
                _yaw += d.x * 0.12f;
                _pitch = Mathf.Clamp(_pitch - d.y * 0.08f, -50f, 70f);
            }
            var touch = Touchscreen.current;
            if (touch == null) return;
            foreach (var pointer in touch.touches)
            {
                if (!pointer.press.isPressed) continue;
                Vector2 pos = pointer.position.ReadValue();
                if (pointer.delta.ReadValue().sqrMagnitude < 0.01f && pointer.press.wasPressedThisFrame) continue;
                if (pos.x > Screen.width * 0.42f && !pointer.press.wasPressedThisFrame)
                {
                    Vector2 d = pointer.delta.ReadValue();
                    _yaw += d.x * 0.08f;
                    _pitch = Mathf.Clamp(_pitch - d.y * 0.06f, -50f, 70f);
                }
            }
#endif
            if (_cam != null)
                _cam.localRotation = Quaternion.Euler(_pitch, 0f, 0f);
            if (_body != null)
                _body.transform.rotation = Quaternion.Euler(0f, _yaw, 0f);
            Session.Yaw = _yaw;
        }

        void SnapBody()
        {
            float floor = Session.Sand.Sample(Session.PosX, Session.PosZ);
            Session.PosX = Mathf.Clamp(Session.PosX, 0.5f, World - 0.5f);
            Session.PosZ = Mathf.Clamp(Session.PosZ, 0.5f, World - 0.5f);
            var next = new Vector3(Session.PosX, floor, Session.PosZ);
            _body.enabled = false;
            _body.transform.position = next;
            _body.enabled = true;
        }

        void SenseTick()
        {
            float range = Session.Mods.Sense;
            bool near = false;
            if (range > 0f)
            {
                for (int i = 0; i < Session.Finds.Items.Length; i++)
                {
                    var item = Session.Finds.Items[i];
                    if (item.Found) continue;
                    float dx = item.X - Session.PosX;
                    float dz = item.Z - Session.PosZ;
                    if (dx * dx + dz * dz <= range * range)
                    {
                        near = true;
                        break;
                    }
                }
            }
            if (near && !_nearTick)
                _oneShot.PlayOneShot(_tickClip);
            _nearTick = near;
        }

        void RebuildSome()
        {
            int dirty = 0;
            int count = _meshes.Length;
            for (int i = 0; i < count; i++)
                if (!_built[i] || Session.Sand.IsChunkDirty(i)) dirty++;
            int budget = FrameBudget.ChunksThisFrame(dirty == 0 ? 0 : Mathf.Max(dirty, 1));
            if (dirty > 2) budget = FrameBudget.MaxChunksPerFrame;
            int made = 0;
            for (int n = 0; n < count && made < budget; n++)
            {
                int i = (_cursor + n) % count;
                if (_built[i] && !Session.Sand.IsChunkDirty(i)) continue;
                BuildChunk(i);
                made++;
                _cursor = (i + 1) % count;
            }
            }

        void BuildChunk(int index)
        {
            int cx = index % Session.Sand.ChunkCount;
            int cz = index / Session.Sand.ChunkCount;
            _buffer.BuildChunk(Session.Sand, cx, cz);
            if (_meshes[index] == null)
            {
                var go = new GameObject("SandChunk");
                go.transform.SetParent(transform, false);
                var filter = go.AddComponent<MeshFilter>();
                var renderer = go.AddComponent<MeshRenderer>();
                var shader = Shader.Find("Sandwright/Sand");
                if (shader == null) shader = Shader.Find("Universal Render Pipeline/Lit");
                renderer.sharedMaterial = new Material(shader);
                _meshes[index] = new Mesh();
                _meshes[index].indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                filter.sharedMesh = _meshes[index];
                _colliders[index] = go.AddComponent<MeshCollider>();
            }
            var mesh = _meshes[index];
            _verts.Clear();
            _colors.Clear();
            for (int v = 0; v < _buffer.VertexCount; v++)
            {
                _verts.Add(new Vector3(_buffer.Px[v], _buffer.Py[v], _buffer.Pz[v]));
                int c = v * 4;
                _colors.Add(new Color32(_buffer.Colors[c], _buffer.Colors[c + 1], _buffer.Colors[c + 2], 255));
            }
            _tris.Clear();
            for (int t = 0; t < _buffer.IndexCount; t++) _tris.Add(_buffer.Triangles[t]);
            mesh.Clear();
            mesh.SetVertices(_verts);
            mesh.SetColors(_colors);
            mesh.SetTriangles(_tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            _built[index] = true;
            Session.Sand.ClearChunk(index);
        }

        void RefreshColliderUnderFeet()
        {
            int x = (int)(Session.PosX / Session.Sand.CellSize) / SandField.ChunkSize;
            int z = (int)(Session.PosZ / Session.Sand.CellSize) / SandField.ChunkSize;
            if (x < 0 || z < 0 || x >= Session.Sand.ChunkCount || z >= Session.Sand.ChunkCount) return;
            int index = z * Session.Sand.ChunkCount + x;
            if (_colliders[index] != null && _meshes[index] != null)
                _colliders[index].sharedMesh = _meshes[index];
        }

        void RefreshHud()
        {
            BagReadout = Session.BagReadout;
            MoneyReadout = Session.MoneyReadout;
            if (_bagText != null) _bagText.text = BagReadout;
            if (_moneyText != null) _moneyText.text = MoneyReadout;
            if (_speedText != null)
            {
                float next = Session.NextMotorKgPerSec - Session.ShownKgPerSec;
                _speedText.text = Session.ShownKgPerSec.ToString("0.00") + " kg/s   +" + next.ToString("0.00");
            }
            if (_promptText != null)
            {
                if (Session.NearDepot()) _promptText.text = "Deposit";
                else if (Session.NearShop()) _promptText.text = "Supply terminal";
                else _promptText.text = "";
            }
            if (_journal != null && _journal.activeSelf && _journalText != null)
                _journalText.text = Session.JournalText();
            if (_shop != null && _shop.activeSelf && _shopText != null)
                _shopText.text = ShopBlurb();
        }

        string ShopBlurb()
        {
            return "Teaspoon, Hand Spade, Field Shovel, Dust Puller, Twin Tank, Storm Turbine\n" +
                   "Speed " + Session.ShownKgPerSec.ToString("0.00") + " kg/s\n" +
                   "Bag " + Session.BagReadout + "\n" + MoneyReadout;
        }

        public void Interact()
        {
            if (Session.NearDepot())
            {
                float pay = Session.SellAtDepot();
                if (pay > 0f) _oneShot.PlayOneShot(_sellClip);
            }
            else if (Session.NearShop())
            {
                _shop.SetActive(!_shop.activeSelf);
            }
            RefreshHud();
        }

        public void ToggleJournal()
        {
            _journal.SetActive(!_journal.activeSelf);
            if (_journal.activeSelf) _journalText.text = Session.JournalText();
        }

        public void TogglePause()
        {
            Session.Paused = !Session.Paused;
            Time.timeScale = Session.Paused ? 0f : 1f;
            _pause.SetActive(Session.Paused);
            if (Session.Paused) SaveNow();
        }

        public void SetQuality(bool high)
        {
            _high = high;
            if (_grains != null) _grains.gameObject.SetActive(high);
            RenderSettings.fogDensity = high ? 0.018f : 0.028f;
            if (_sun != null)
                _sun.shadows = high ? LightShadows.Soft : LightShadows.None;
        }

        void TryLoad()
        {
            string path = SavePath();
            if (!System.IO.File.Exists(path) && !System.IO.File.Exists(path + ".bak")) return;
            try
            {
                Session = SaveFiles.Read(path, Session.Sand.Resolution, Session.Sand.WorldSize);
            }
            catch (System.Exception)
            {
                Session = new GameSession(Session.Sand.Resolution, Session.Sand.WorldSize);
            }
        }

        public void SaveNow()
        {
            try
            {
                SaveFiles.Write(SavePath(), SaveCodec.Write(Session));
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning(ex.Message);
            }
        }

        static string SavePath()
        {
            return System.IO.Path.Combine(Application.persistentDataPath, "sandwright.json");
        }

        void OnApplicationPause(bool paused)
        {
            if (paused) SaveNow();
        }

        void OnApplicationQuit()
        {
            SaveNow();
        }
    }

    public sealed class StickPad : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        public LotComposer Target;
        RectTransform _rect;

        void Awake() { _rect = (RectTransform)transform; }

        public void OnPointerDown(PointerEventData eventData) { Drag(eventData); }
        public void OnDrag(PointerEventData eventData) { Drag(eventData); }
        public void OnPointerUp(PointerEventData eventData) { if (Target != null) Target.SetMove(Vector2.zero); }

        void Drag(PointerEventData eventData)
        {
            Vector2 local;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(_rect, eventData.position, eventData.pressEventCamera, out local);
            Vector2 size = _rect.rect.size;
            float x = local.x / (size.x * 0.5f) - 1f;
            float y = local.y / (size.y * 0.5f) - 1f;
            float ox, oy;
            Stick.ApplyDeadzone(Mathf.Clamp(x, -1f, 1f), Mathf.Clamp(y, -1f, 1f), 0.18f, out ox, out oy);
            if (Target != null) Target.SetMove(new Vector2(ox, oy));
        }
    }

    public sealed class HoldPad : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
    {
        public LotComposer Target;
        public bool Dig;

        public void OnPointerDown(PointerEventData eventData)
        {
            if (Target == null) return;
            if (Dig) Target.SetDig(true);
            else Target.SetSprint(true);
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (Target == null) return;
            if (Dig) Target.SetDig(false);
            else Target.SetSprint(false);
        }
    }
}
