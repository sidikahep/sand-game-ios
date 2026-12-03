using System;
using System.IO;
using CoreAnimation;
using CoreGraphics;
using Foundation;
using ObjCRuntime;
using Sandwright.Sim;
using SceneKit;
using UIKit;
using nfloat = System.Runtime.InteropServices.NFloat;

namespace Sandwright.iOS
{
    public static class Program
    {
        static void Main(string[] args)
        {
            UIApplication.Main(args, null, typeof(AppDelegate));
        }
    }

    [Register("AppDelegate")]
    public class AppDelegate : UIApplicationDelegate
    {
        public override UIWindow Window { get; set; }

        public override bool FinishedLaunching(UIApplication application, NSDictionary launchOptions)
        {
            NSDictionary info = NSBundle.MainBundle.InfoDictionary;
            bool scenes = info != null && info.ContainsKey(new NSString("UIApplicationSceneManifest"));
            if (!scenes) Show(new UIWindow(UIScreen.MainScreen.Bounds));
            return true;
        }

        internal static void Show(UIWindow window)
        {
            window.BackgroundColor = UIColor.FromRGBA(0.93f, 0.62f, 0.36f, 1f);
            window.RootViewController = new GameViewController();
            window.MakeKeyAndVisible();
        }

        public override void DidEnterBackground(UIApplication application)
        {
            if (GameViewController.Active != null) GameViewController.Active.SaveNow();
        }

        public override void WillTerminate(UIApplication application)
        {
            if (GameViewController.Active != null) GameViewController.Active.SaveNow();
        }

        public override UIInterfaceOrientationMask GetSupportedInterfaceOrientations(UIApplication application, UIWindow forWindow)
        {
            return UIInterfaceOrientationMask.Landscape;
        }
    }

    [Register("SceneDelegate")]
    public class SceneDelegate : UIWindowSceneDelegate
    {
        public override UIWindow Window { get; set; }

        public override void WillConnect(UIScene scene, UISceneSession session, UISceneConnectionOptions connectionOptions)
        {
            var windowScene = scene as UIWindowScene;
            if (windowScene == null) return;
            Window = new UIWindow(windowScene);
            AppDelegate.Show(Window);
        }
    }

    public sealed class GameViewController : UIViewController
    {
        public const int Resolution = 64;
        public const float World = 40f;

        public static GameViewController Active;

        readonly SandMeshBuffer _mesh = new SandMeshBuffer();
        readonly int[] _dirty = new int[64];

        GameSession _session;
        SCNView _sceneView;
        SCNNode _camera;
        SCNNode[] _chunks;
        int _chunksPerSide;
        StickView _stick;
        UIButton _dig;
        UIButton _sprint;
        UIButton _burst;
        UIButton _interact;
        UIButton _notesButton;
        UIButton _pauseButton;
        UILabel _hud;
        UILabel _toast;
        UIScrollView _shop;
        UITextView _notes;
        UIPanGestureRecognizer _look;
        CADisplayLink _link;
        double _lastTime = -1;
        float _pitch;
        float _saveIn;
        bool _digging;
        bool _sprinting;
        bool _pausedMenu;

        public GameViewController()
        {
            Active = this;
        }

        public override bool PrefersStatusBarHidden()
        {
            return true;
        }

        public override bool PrefersHomeIndicatorAutoHidden
        {
            get { return true; }
        }

        public override UIInterfaceOrientationMask GetSupportedInterfaceOrientations()
        {
            return UIInterfaceOrientationMask.Landscape;
        }

        public override UIInterfaceOrientation PreferredInterfaceOrientationForPresentation()
        {
            return UIInterfaceOrientation.LandscapeLeft;
        }

        public override void ViewDidLoad()
        {
            base.ViewDidLoad();
            View.BackgroundColor = UIColor.FromRGBA(0.93f, 0.62f, 0.36f, 1f);
            BuildControls();
            try
            {
                _session = LoadSession();
                BuildScene();
            }
            catch (Exception ex)
            {
                _toast.Text = ex.Message;
                _hud.Text = "Sandwright";
                return;
            }
            AimCamera();
            _link = CADisplayLink.Create(this, new Selector("onFrame:"));
            _link.AddToRunLoop(NSRunLoop.Main, NSRunLoopMode.Common);
            _saveIn = 30f;
            LayoutHud();
        }

        void BuildControls()
        {
            _stick = new StickView();
            _dig = Button("DIG");
            _dig.AddTarget((s, e) => { _digging = true; }, UIControlEvent.TouchDown);
            _dig.AddTarget((s, e) => { _digging = false; }, UIControlEvent.TouchUpInside | UIControlEvent.TouchUpOutside | UIControlEvent.TouchCancel);
            _sprint = Button("RUN");
            _sprint.AddTarget((s, e) => { _sprinting = true; }, UIControlEvent.TouchDown);
            _sprint.AddTarget((s, e) => { _sprinting = false; }, UIControlEvent.TouchUpInside | UIControlEvent.TouchUpOutside | UIControlEvent.TouchCancel);
            _burst = Button("BURST");
            _burst.AddTarget((s, e) =>
            {
                if (_session != null && _session.TryBurst()) _toast.Text = "Burst";
                else _toast.Text = "Burst cooling";
            }, UIControlEvent.TouchUpInside);
            _interact = Button("SELL");
            _interact.AddTarget((s, e) => Use(), UIControlEvent.TouchUpInside);
            _notesButton = Button("NOTES");
            _notesButton.AddTarget((s, e) => ShowNotes(true), UIControlEvent.TouchUpInside);
            _pauseButton = Button("II");
            _pauseButton.AddTarget((s, e) => TogglePause(), UIControlEvent.TouchUpInside);
            _hud = new UILabel();
            _hud.Text = "Sandwright";
            _hud.Lines = 2;
            _hud.TextColor = UIColor.White;
            _hud.Font = UIFont.BoldSystemFontOfSize(16);
            _toast = new UILabel();
            _toast.TextColor = UIColor.FromRGBA(1f, 0.95f, 0.8f, 1f);
            _toast.Font = UIFont.SystemFontOfSize(15);
            _toast.TextAlignment = UITextAlignment.Center;
            _shop = new UIScrollView();
            _shop.BackgroundColor = UIColor.FromRGBA(0.08f, 0.05f, 0.03f, 0.92f);
            _shop.Hidden = true;
            _notes = new UITextView();
            _notes.BackgroundColor = UIColor.FromRGBA(0.1f, 0.07f, 0.04f, 0.94f);
            _notes.TextColor = UIColor.FromRGBA(0.96f, 0.9f, 0.78f, 1f);
            _notes.Font = UIFont.SystemFontOfSize(16);
            _notes.Editable = false;
            _notes.Hidden = true;
            View.AddSubview(_stick);
            View.AddSubview(_dig);
            View.AddSubview(_sprint);
            View.AddSubview(_burst);
            View.AddSubview(_interact);
            View.AddSubview(_notesButton);
            View.AddSubview(_pauseButton);
            View.AddSubview(_hud);
            View.AddSubview(_toast);
            View.AddSubview(_shop);
            View.AddSubview(_notes);
            _look = new UIPanGestureRecognizer(this, new Selector("onLook:"));
            _look.CancelsTouchesInView = false;
            View.AddGestureRecognizer(_look);
        }

        void BuildScene()
        {
            var scene = new SCNScene();
            scene.Background.Contents = UIColor.FromRGBA(0.93f, 0.62f, 0.36f, 1f);
            scene.FogStartDistance = 18;
            scene.FogEndDistance = 72;
            scene.FogColor = UIColor.FromRGBA(0.86f, 0.58f, 0.32f, 1f);

            var sun = new SCNNode();
            sun.Light = new SCNLight();
            sun.Light.LightType = SCNLightType.Directional;
            sun.Light.Intensity = 1100;
            sun.Light.Color = UIColor.FromRGBA(1f, 0.93f, 0.78f, 1f);
            sun.EulerAngles = new SCNVector3(-0.9f, 0.5f, 0f);
            scene.RootNode.AddChildNode(sun);

            var ambient = new SCNNode();
            ambient.Light = new SCNLight();
            ambient.Light.LightType = SCNLightType.Ambient;
            ambient.Light.Intensity = 420;
            ambient.Light.Color = UIColor.FromRGBA(1f, 0.82f, 0.62f, 1f);
            scene.RootNode.AddChildNode(ambient);

            _chunksPerSide = _session.Sand.Resolution / SandField.ChunkSize;
            _chunks = new SCNNode[_chunksPerSide * _chunksPerSide];
            for (int i = 0; i < _chunks.Length; i++)
            {
                _chunks[i] = new SCNNode();
                scene.RootNode.AddChildNode(_chunks[i]);
                Rebuild(i);
            }
            _session.Sand.ClearDirty();
            Dress(scene);

            _camera = new SCNNode();
            _camera.Camera = new SCNCamera();
            _camera.Camera.FieldOfView = 68;
            _camera.Camera.ZNear = 0.08;
            _camera.Camera.ZFar = 180;
            scene.RootNode.AddChildNode(_camera);

            _sceneView = new SCNView(View.Bounds);
            _sceneView.AutoresizingMask = UIViewAutoresizing.FlexibleWidth | UIViewAutoresizing.FlexibleHeight;
            _sceneView.Scene = scene;
            _sceneView.Playing = true;
            _sceneView.RendersContinuously = true;
            _sceneView.AntialiasingMode = SCNAntialiasingMode.Multisampling2X;
            _sceneView.UserInteractionEnabled = false;
            _sceneView.BackgroundColor = UIColor.FromRGBA(0.93f, 0.62f, 0.36f, 1f);
            View.InsertSubview(_sceneView, 0);
        }

        public override void ViewDidLayoutSubviews()
        {
            base.ViewDidLayoutSubviews();
            LayoutHud();
        }

        void LayoutHud()
        {
            if (_dig == null || _stick == null || _hud == null || View == null) return;
            if (View.Bounds.Width < 2f || View.Bounds.Height < 2f) return;
            if (_sceneView != null) _sceneView.Frame = View.Bounds;
            UIEdgeInsets inset = View.SafeAreaInsets;
            float sw = (float)View.Bounds.Width;
            float sh = (float)View.Bounds.Height;
            HudLayout hud = HudLayout.Build(sw, sh, (float)inset.Left, (float)inset.Bottom, (float)inset.Right, (float)inset.Top);
            Place(_stick, hud.Move, sh);
            _stick.Layer.CornerRadius = (nfloat)(Math.Min(hud.Move.W, hud.Move.H) * 0.5f);
            Place(_dig, hud.Dig, sh);
            Place(_sprint, hud.Sprint, sh);
            Place(_interact, hud.Interact, sh);
            Place(_notesButton, hud.Journal, sh);
            Place(_pauseButton, hud.Pause, sh);
            _burst.Frame = new CGRect(_sprint.Frame.X, _sprint.Frame.Y - 108, _sprint.Frame.Width, 96);
            _hud.Frame = new CGRect(inset.Left + 16, inset.Top + 8, sw * 0.62f, 52);
            _toast.Frame = new CGRect(sw * 0.25f, inset.Top + 56, sw * 0.5f, 24);
            ScreenRect panel = hud.Panel;
            var panelFrame = new CGRect(panel.X, sh - panel.Y - panel.H, panel.W, panel.H);
            _shop.Frame = panelFrame;
            _notes.Frame = panelFrame;
        }

        [Export("onLook:")]
        void OnLook(UIPanGestureRecognizer gesture)
        {
            if (_session == null || _shop == null || _notes == null) return;
            if (_pausedMenu || !_shop.Hidden || !_notes.Hidden) return;
            CGPoint point = gesture.LocationInView(View);
            HudLayout hud = CurrentHud();
            if (!hud.Look.Contains((float)point.X, (float)(View.Bounds.Height - point.Y))) return;
            CGPoint delta = gesture.TranslationInView(View);
            _session.Yaw -= (float)delta.X * 0.0045f;
            _pitch -= (float)delta.Y * 0.0035f;
            if (_pitch < -0.65f) _pitch = -0.65f;
            if (_pitch > 0.85f) _pitch = 0.85f;
            gesture.SetTranslation(CGPoint.Empty, View);
        }

        void AimCamera()
        {
            if (_session == null || _camera == null) return;
            float yaw = _session.Yaw;
            float fx = (float)Math.Sin(yaw);
            float fz = (float)Math.Cos(yaw);
            float eye = Footing.FloorY(_session.Sand, _session.PosX, _session.PosZ) + 1.55f;
            float cl = (float)Math.Cos(_pitch);
            _camera.Position = new SCNVector3(_session.PosX, eye, _session.PosZ);
            _camera.Look(new SCNVector3(
                _session.PosX + fx * cl,
                eye + (float)Math.Sin(_pitch),
                _session.PosZ + fz * cl));
        }

        [Export("onFrame:")]
        void OnFrame(CADisplayLink link)
        {
            if (_session == null || _stick == null || _camera == null) return;
            float dt = 0.016f;
            if (_lastTime > 0) dt = (float)(link.Timestamp - _lastTime);
            _lastTime = link.Timestamp;
            if (dt < 0f) dt = 0f;
            if (dt > 0.05f) dt = 0.05f;

            float yaw = _session.Yaw;
            float fx = (float)Math.Sin(yaw);
            float fz = (float)Math.Cos(yaw);
            float rx = (float)Math.Cos(yaw);
            float rz = -(float)Math.Sin(yaw);
            float mx = rx * _stick.AxisX + fx * _stick.AxisY;
            float mz = rz * _stick.AxisX + fz * _stick.AxisY;
            if (!_pausedMenu) _session.Tick(dt, _sprinting, mx, mz);
            if (_digging && !_pausedMenu && _shop.Hidden && _notes.Hidden)
                _session.DigWorld(_session.PosX + fx * 1.7f, _session.PosZ + fz * 1.7f, dt);

            int dirty = _session.Sand.CopyDirty(_dirty);
            int budget = FrameBudget.ChunksThisFrame(dirty);
            for (int i = 0; i < budget; i++)
            {
                int index = _dirty[i];
                Rebuild(index);
                _session.Sand.ClearChunk(index);
            }

            AimCamera();

            bool depot = _session.NearDepot();
            bool shop = _session.NearShop();
            _interact.Hidden = !depot && !shop;
            if (depot) _interact.SetTitle("SELL", UIControlState.Normal);
            else if (shop) _interact.SetTitle("SHOP", UIControlState.Normal);
            _burst.Hidden = !_session.Mods.Burst;
            _look.Enabled = _shop.Hidden && _notes.Hidden;
            _hud.Text = _session.MoneyReadout + "    " + _session.BagReadout
                + "\n" + _session.ShownKgPerSec.ToString("0.00") + " kg/s    "
                + ((int)(_session.Sand.Progress * 100f)) + "%    stamina "
                + ((int)_session.Stamina.Current);

            if (!_pausedMenu)
            {
                _saveIn -= dt;
                if (_saveIn <= 0f)
                {
                    _saveIn = 30f;
                    SaveNow();
                }
            }
        }

        public void SaveNow()
        {
            if (_session == null) return;
            try
            {
                SaveFiles.Write(SavePath(), SaveCodec.Write(_session));
            }
            catch (Exception ex)
            {
                Console.WriteLine(ex.Message);
            }
        }

        public override void ViewWillDisappear(bool animated)
        {
            base.ViewWillDisappear(animated);
            if (_link != null) _link.Invalidate();
            SaveNow();
        }

        void Use()
        {
            if (_session.NearDepot())
            {
                float paid = _session.SellAtDepot();
                _toast.Text = paid > 0f ? "Sold $" + paid.ToString("0.00") : "Bag empty";
                return;
            }
            if (_session.NearShop())
            {
                _shop.Hidden = false;
                _notes.Hidden = true;
                FillShop();
            }
        }

        void TogglePause()
        {
            _pausedMenu = !_pausedMenu;
            _session.Paused = _pausedMenu;
            _digging = false;
            _sprinting = false;
            if (_pausedMenu)
            {
                ShowNotes(true);
                _notes.Text = _session.JournalText()
                    + "\n\nPaused. Notes again closes this. Respec needs an empty bag."
                    + "\nStorm refills the lot after it is clear.";
            }
            else
            {
                _notes.Hidden = true;
                SaveNow();
            }
        }

        void ShowNotes(bool show)
        {
            if (!show)
            {
                _notes.Hidden = true;
                return;
            }
            _notes.Text = _session.JournalText();
            _notes.Hidden = false;
            _shop.Hidden = true;
            if (_pausedMenu) _notes.Text = _session.JournalText() + "\n\nPaused.";
        }

        void FillShop()
        {
            foreach (UIView child in _shop.Subviews) child.RemoveFromSuperview();
            nfloat width = _shop.Bounds.Width - 28;
            if (width < 120) width = 280;
            nfloat y = 16;
            y = ShopButton("Close", 16, y, width, () => { _shop.Hidden = true; });
            for (int i = 0; i < Economy.ToolName.Length; i++)
            {
                int index = i;
                string title = Economy.ToolName[index] + "   $" + Economy.ToolPrice[index].ToString("0");
                y = ShopButton(title, 16, y, width, () =>
                {
                    _toast.Text = _session.BuyTool((ToolId)index).ToString();
                    FillShop();
                });
            }
            y = ShopButton(UpgradeTitle("Motor", UpgradeLine.Motor), 16, y, width, () => BuyLine(UpgradeLine.Motor));
            y = ShopButton(UpgradeTitle("Nozzle", UpgradeLine.Nozzle), 16, y, width, () => BuyLine(UpgradeLine.Nozzle));
            y = ShopButton(UpgradeTitle("Buyer", UpgradeLine.Buyer), 16, y, width, () => BuyLine(UpgradeLine.Buyer));
            y = ShopButton(UpgradeTitle("Bag", UpgradeLine.Bag), 16, y, width, () => BuyLine(UpgradeLine.Bag));
            SkillDef[] defs = _session.Skills.Defs;
            for (int i = 0; i < defs.Length; i++)
            {
                SkillDef def = defs[i];
                string title = def.Title + "   " + (_session.Skills.Owns(def.Id) ? "owned" : def.Cost + " pt");
                string id = def.Id;
                y = ShopButton(title, 16, y, width, () =>
                {
                    _toast.Text = _session.TryBuySkill(id) ? "Learned" : "Cannot learn";
                    FillShop();
                });
            }
            y = ShopButton("Respec", 16, y, width, () =>
            {
                _toast.Text = _session.TryRespec() ? "Skills reset" : "Empty the bag first";
                FillShop();
            });
            y = ShopButton("Call sandstorm", 16, y, width, () =>
            {
                _toast.Text = _session.CallSandstorm() ? "The dune is back" : "Lot is not clear";
                FillShop();
            });
            _shop.ContentSize = new CGSize(_shop.Bounds.Width, y + 24);
        }

        void BuyLine(UpgradeLine line)
        {
            _toast.Text = _session.BuyUpgrade(line).ToString();
            FillShop();
        }

        string UpgradeTitle(string name, UpgradeLine line)
        {
            float price = NextPrice(line);
            if (price < 0f) return name + "   maxed";
            return name + "   $" + price.ToString("0");
        }

        float NextPrice(UpgradeLine line)
        {
            Economy economy = _session.Economy;
            if (line == UpgradeLine.Motor)
            {
                if (economy.Motor >= Economy.MotorPrice.Length - 1) return -1f;
                return Economy.MotorPrice[economy.Motor + 1];
            }
            if (line == UpgradeLine.Nozzle)
            {
                if (economy.Nozzle >= Economy.NozzlePrice.Length - 1) return -1f;
                return Economy.NozzlePrice[economy.Nozzle + 1];
            }
            if (line == UpgradeLine.Buyer)
            {
                if (economy.Buyer >= Economy.BuyerPrice.Length - 1) return -1f;
                return Economy.BuyerPrice[economy.Buyer + 1];
            }
            if (economy.Bag >= Economy.BagPrice.Length - 1) return -1f;
            return Economy.BagPrice[economy.Bag + 1];
        }

        nfloat ShopButton(string title, nfloat x, nfloat y, nfloat width, Action tap)
        {
            UIButton button = Button(title);
            button.Frame = new CGRect(x, y, width, 44);
            button.HorizontalAlignment = UIControlContentHorizontalAlignment.Left;
            button.AddTarget((s, e) => tap(), UIControlEvent.TouchUpInside);
            _shop.AddSubview(button);
            return y + 52;
        }

        void Rebuild(int index)
        {
            if (index < 0 || index >= _chunks.Length) return;
            int cx = index % _chunksPerSide;
            int cz = index / _chunksPerSide;
            _mesh.BuildChunk(_session.Sand, cx, cz);
            int count = _mesh.VertexCount;
            var packed = new float[count * 3];
            var colors = new byte[count * 4];
            for (int i = 0; i < count; i++)
            {
                packed[i * 3] = _mesh.Px[i];
                packed[i * 3 + 1] = _mesh.Py[i];
                packed[i * 3 + 2] = _mesh.Pz[i];
                int c = i * 4;
                colors[c] = _mesh.Colors[c];
                colors[c + 1] = _mesh.Colors[c + 1];
                colors[c + 2] = _mesh.Colors[c + 2];
                colors[c + 3] = 255;
            }
            var positionBytes = new byte[packed.Length * 4];
            Buffer.BlockCopy(packed, 0, positionBytes, 0, positionBytes.Length);
            SCNGeometrySource positions = SCNGeometrySource.FromData(
                NSData.FromArray(positionBytes),
                SCNGeometrySourceSemantic.Vertex,
                count,
                true,
                3,
                4,
                0,
                12);
            SCNGeometrySource tint = SCNGeometrySource.FromData(
                NSData.FromArray(colors),
                SCNGeometrySourceSemantic.Color,
                count,
                false,
                4,
                1,
                0,
                4);
            var indexBytes = new byte[_mesh.IndexCount * 4];
            Buffer.BlockCopy(_mesh.Triangles, 0, indexBytes, 0, indexBytes.Length);
            SCNGeometryElement faces = SCNGeometryElement.FromData(
                NSData.FromArray(indexBytes),
                SCNGeometryPrimitiveType.Triangles,
                _mesh.IndexCount / 3,
                4);
            SCNGeometry geometry = SCNGeometry.Create(new[] { positions, tint }, new[] { faces });
            var material = new SCNMaterial();
            material.LightingModelName = SCNLightingModel.Constant;
            material.Diffuse.Contents = UIColor.White;
            material.DoubleSided = true;
            geometry.FirstMaterial = material;
            _chunks[index].Geometry = geometry;
        }

        void Dress(SCNScene scene)
        {
            float y0 = _session.Sand.Sample(World * 0.5f, World * 0.5f);
            Box(scene, World * 0.5f, y0 + 0.7f, -0.3f, World, 1.4f, 0.35f, 0.42f, 0.28f, 0.14f);
            Box(scene, World * 0.5f, y0 + 0.7f, World + 0.3f, World, 1.4f, 0.35f, 0.42f, 0.28f, 0.14f);
            Box(scene, -0.3f, y0 + 0.7f, World * 0.5f, 0.35f, 1.4f, World, 0.42f, 0.28f, 0.14f);
            Box(scene, World + 0.3f, y0 + 0.7f, World * 0.5f, 0.35f, 1.4f, World, 0.42f, 0.28f, 0.14f);
            float depotY = _session.Sand.Sample(GameSession.DepotX, GameSession.DepotZ);
            Box(scene, GameSession.DepotX, depotY + 1.1f, GameSession.DepotZ, 2.2f, 2.2f, 1.6f, 0.28f, 0.22f, 0.16f);
            float shopY = _session.Sand.Sample(GameSession.ShopX, GameSession.ShopZ);
            Box(scene, GameSession.ShopX, shopY + 1.3f, GameSession.ShopZ, 2.4f, 2.6f, 1.8f, 0.2f, 0.28f, 0.24f);
            Palm(scene, 4f, 14f);
            Palm(scene, 28f, 8f);
            Palm(scene, 33f, 30f);
            Dune(scene, -16f, 8f, 18f, 7f);
            Dune(scene, 52f, 6f, -8f, 9f);
            Dune(scene, 18f, 10f, 58f, 11f);
            var lamp = SCNSphere.Create(0.18f);
            lamp.FirstMaterial.LightingModelName = SCNLightingModel.Constant;
            lamp.FirstMaterial.Diffuse.Contents = UIColor.FromRGBA(1f, 0.82f, 0.45f, 1f);
            var lampNode = new SCNNode { Geometry = lamp };
            lampNode.Position = new SCNVector3(GameSession.DepotX, depotY + 2.6f, GameSession.DepotZ + 1.2f);
            scene.RootNode.AddChildNode(lampNode);
        }

        static void Box(SCNScene scene, float x, float y, float z, float w, float h, float d, float r, float g, float b)
        {
            SCNBox box = SCNBox.Create(w, h, d, 0.02f);
            box.FirstMaterial.LightingModelName = SCNLightingModel.Lambert;
            box.FirstMaterial.Diffuse.Contents = UIColor.FromRGBA(r, g, b, 1f);
            var node = new SCNNode { Geometry = box };
            node.Position = new SCNVector3(x, y, z);
            scene.RootNode.AddChildNode(node);
        }

        void Palm(SCNScene scene, float x, float z)
        {
            float y = _session.Sand.Sample(x, z);
            SCNCylinder trunk = SCNCylinder.Create(0.18f, 3.2f);
            trunk.FirstMaterial.LightingModelName = SCNLightingModel.Lambert;
            trunk.FirstMaterial.Diffuse.Contents = UIColor.FromRGBA(0.36f, 0.24f, 0.12f, 1f);
            var trunkNode = new SCNNode { Geometry = trunk };
            trunkNode.Position = new SCNVector3(x, y + 1.6f, z);
            scene.RootNode.AddChildNode(trunkNode);
            SCNSphere crown = SCNSphere.Create(1.1f);
            crown.FirstMaterial.LightingModelName = SCNLightingModel.Lambert;
            crown.FirstMaterial.Diffuse.Contents = UIColor.FromRGBA(0.18f, 0.38f, 0.16f, 1f);
            var crownNode = new SCNNode { Geometry = crown };
            crownNode.Position = new SCNVector3(x, y + 3.5f, z);
            scene.RootNode.AddChildNode(crownNode);
        }

        static void Dune(SCNScene scene, float x, float y, float z, float radius)
        {
            SCNSphere sphere = SCNSphere.Create(radius);
            sphere.FirstMaterial.LightingModelName = SCNLightingModel.Lambert;
            sphere.FirstMaterial.Diffuse.Contents = UIColor.FromRGBA(0.82f, 0.58f, 0.28f, 1f);
            var node = new SCNNode { Geometry = sphere };
            node.Position = new SCNVector3(x, y, z);
            scene.RootNode.AddChildNode(node);
        }

        HudLayout CurrentHud()
        {
            UIEdgeInsets inset = View.SafeAreaInsets;
            return HudLayout.Build(
                (float)View.Bounds.Width,
                (float)View.Bounds.Height,
                (float)inset.Left,
                (float)inset.Bottom,
                (float)inset.Right,
                (float)inset.Top);
        }

        static void Place(UIView view, ScreenRect rect, float screenHeight)
        {
            view.Frame = new CGRect(rect.X, screenHeight - rect.Y - rect.H, rect.W, rect.H);
        }

        static UIButton Button(string title)
        {
            var button = new UIButton(UIButtonType.Custom);
            button.SetTitle(title, UIControlState.Normal);
            button.SetTitleColor(UIColor.White, UIControlState.Normal);
            button.TitleLabel.Font = UIFont.BoldSystemFontOfSize(15);
            button.BackgroundColor = UIColor.FromRGBA(0.16f, 0.1f, 0.06f, 0.92f);
            button.Layer.CornerRadius = 16;
            button.HorizontalAlignment = UIControlContentHorizontalAlignment.Center;
            return button;
        }

        static GameSession LoadSession()
        {
            try
            {
                string path = SavePath();
                if (File.Exists(path)) return SaveFiles.Read(path, Resolution, World);
            }
            catch (Exception ex)
            {
                Console.WriteLine(ex.Message);
            }
            var session = new GameSession(Resolution, World);
            session.Yaw = (float)Math.PI;
            return session;
        }

        static string SavePath()
        {
            string dir = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            return Path.Combine(dir, "sandwright.json");
        }
    }

    sealed class StickView : UIView
    {
        public float AxisX;
        public float AxisY;

        public StickView()
        {
            BackgroundColor = UIColor.FromRGBA(1f, 1f, 1f, 0.14f);
            MultipleTouchEnabled = false;
        }

        public override void TouchesBegan(NSSet touches, UIEvent evt)
        {
            Track(touches);
        }

        public override void TouchesMoved(NSSet touches, UIEvent evt)
        {
            Track(touches);
        }

        public override void TouchesEnded(NSSet touches, UIEvent evt)
        {
            AxisX = 0f;
            AxisY = 0f;
        }

        public override void TouchesCancelled(NSSet touches, UIEvent evt)
        {
            AxisX = 0f;
            AxisY = 0f;
        }

        void Track(NSSet touches)
        {
            var touch = touches.AnyObject as UITouch;
            if (touch == null) return;
            CGPoint point = touch.LocationInView(this);
            float cx = (float)Bounds.Width * 0.5f;
            float cy = (float)Bounds.Height * 0.5f;
            if (cx < 1f) cx = 1f;
            if (cy < 1f) cy = 1f;
            float dx = ((float)point.X - cx) / cx;
            float dy = (cy - (float)point.Y) / cy;
            if (dx > 1f) dx = 1f;
            if (dx < -1f) dx = -1f;
            if (dy > 1f) dy = 1f;
            if (dy < -1f) dy = -1f;
            Stick.ApplyDeadzone(dx, dy, 0.18f, out AxisX, out AxisY);
        }
    }
}
