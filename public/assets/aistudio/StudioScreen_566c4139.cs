using System;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using Wildbrush.Explore;
using Wildbrush.Land;
using Wildbrush.Scenery;
using Wildbrush.Wildlife;
using Wildbrush.World;

namespace Wildbrush.Studio
{
    /// <summary>Painting from above, the glide down, walking, and back: wires pointer to world to picture.</summary>
    public sealed partial class StudioScreen : MonoBehaviour
    {
        private const float DownTime = 2f, UpTime = 1.4f;
        private const float RebuildEvery = .08f, WalkField = 60f;
        // A closing tab gives no time to write: in a browser what is painted is kept at once.
        private static readonly float RememberEvery = WebPage.InBrowser ? 4f : 10f, SaveAfter = WebPage.InBrowser ? 0f : 1.5f;

        private static readonly string PhotoHelp = WebPage.InBrowser ? "  ·  P photo" : "";
        private static readonly string VisitHelp = WebPage.InBrowser ? "K keeps this world  ·  " : "";
        public WorldData World { get; private set; }
        public CabinLife Life => life;
        public Herd Herd { get; private set; }
        public WorldView View { get; private set; }
        public OrbitCamera Orbit { get; private set; }
        public bool HelpShown => help;
        public Explorer Walker { get; private set; }
        public Tool Tool { get; private set; } = Tool.Forest;
        public float Radius { get; private set; } = 10f;
        /// <summary>True while the camera is on its way down or up.</summary>
        public bool Moving => travel >= 0f;

        private readonly CabinLife life = new CabinLife();
        private Painting brush;
        private WildlifeView creatures;
        private SeaLifeView sea;
        private StudioSounds sounds;
        /// <summary>The film's hand on the brush, and its feet: null when a player plays.</summary>
        public Vector3? Hand { get; set; }
        public Controls? Drive { get; set; }
        private readonly DayClock clock = new DayClock();
        private const float HoldToStop = 1f, FallAsleep = 1.4f, Wake = 1.8f;
        private float timeHeld = -1f, sleeping = -1f, sayUntil;
        private string said;
        private bool woken;
        private GUIStyle small;

        /// <summary>0 to 1: how far the picture has faded for sleep.</summary>
        public float Veil => sleeping < 0f ? 0f : sleeping < FallAsleep ? sleeping / FallAsleep : 1f - (sleeping - FallAsleep) / Wake;
        private BrushRing ring;
        private Toolbar toolbar;
        private Camera view;
        private string savePath;
        private Area changed;
        private float lastRebuild, rememberAt, saveAt = -1f, travel = -1f;
        private bool help = true, climbing;
        private Vector3 fromPosition;
        private Quaternion fromLook;
        private float fromField;
        private Vector3? aim;
        private GUIStyle text;
        private string hint;
        private float hintShown;
        private float turn, nextRing, nextDuck;
        /// <summary>No words on screen (the film).</summary>
        public bool Quiet { get; set; }

        public static StudioScreen Open(Kit kit, Camera camera, string savePath, bool rememberVolume = true,
            WorldData visiting = null)
        {
            var studio = new GameObject("Studio").AddComponent<StudioScreen>();
            studio.visit = visiting;
            studio.Visiting = visiting != null;
            studio.Begin(kit, camera, savePath);
            studio.sounds = new StudioSounds(studio.World, rememberVolume);
            studio.Herd.Flushed += studio.Flew;
            if (studio.Visiting) studio.StepIn();
            return studio;
        }

        private void Begin(Kit kit, Camera camera, string path)
        {
            view = camera;
            view.nearClipPlane = .1f;
            view.farClipPlane = 1500f;
            savePath = path;
            World = visit ?? LoadOrNew();
            brush = new Painting(World);
            View = new WorldView(kit, World);
            Orbit = new OrbitCamera(camera);
            ring = new BrushRing();
            toolbar = new Toolbar();
            Herd = new Herd(World, World.Seed);
            creatures = new WildlifeView(kit, World, Herd);
            creatures.Show(false);
            sea = new SeaLifeView(kit);
            Spray.Struck += Struck;
            Frame();
            View.Finish(Orbit.Target, view, false);
            WebPage.OnHide(gameObject.name);
        }

        private void Say(string words, float seconds)
        {
            said = words;
            sayUntil = Time.unscaledTime + seconds;
        }

        /// <summary>The clock runs while painting and walking; T moves it on, holding T stops it.</summary>
        private void Time_(Keyboard keys)
        {
            if (keys != null)
            {
                if (keys.tKey.wasPressedThisFrame) timeHeld = 0f;
                if (timeHeld >= 0f && keys.tKey.isPressed && (timeHeld += Time.unscaledDeltaTime) >= HoldToStop)
                {
                    timeHeld = -1f;
                    World.Stopped = !World.Stopped;
                    said = World.Stopped ? "time stands still" : "time runs again";
                    sayUntil = Time.unscaledTime + 2.5f;
                    saveAt = Time.unscaledTime;
                }
                if (timeHeld >= 0f && keys.tKey.wasReleasedThisFrame)
                {
                    timeHeld = -1f;
                    clock.Next(World);
                    saveAt = Time.unscaledTime + SaveAfter + DayClock.GlideSeconds;
                }
            }
            clock.Tick(World, Time.deltaTime);
            Atmosphere.Day(World.Hour);
        }

        /// <summary>Close one's eyes in the bed and wake at seven.</summary>
        public void GoToSleep()
        {
            sleeping = 0f;
            woken = false;
        }

        private void Sleep()
        {
            sleeping += Time.deltaTime;
            if (!woken && sleeping >= FallAsleep)
            {
                woken = true;
                clock.Sleep(World);
                saveAt = Time.unscaledTime;
            }
            if (sleeping >= FallAsleep + Wake) sleeping = -1f;
            view.transform.SetPositionAndRotation(Walker.Eye, Quaternion.Euler(Walker.Pitch, Walker.Yaw, 0));
        }

        /// <summary>The next point of a scripted stroke.</summary>
        public void Draw(Tool tool, float radius, Vector2 at, bool began)
        {
            Tool = tool;
            Radius = radius;
            Hand = new Vector3(at.x, Mathf.Max(World.Height(at.x, at.y), 0f), at.y);
            Stroke(began ? brush.Begin(tool, radius, at.x, at.y) : brush.Extend(at.x, at.y), began);
        }

        /// <summary>Take a tool in hand without painting (the pictures of the toolbar).</summary>
        public void Take(Tool tool)
        {
            Tool = tool;
            Settle(); // its sliders
        }

        public void Lift()
        {
            brush.End();
            Hand = null;
        }

        /// <summary>Back to untouched land (the film paints it again).</summary>
        public void Wipe()
        {
            World.Clear();
            World.Left = null;
            Herd.Animals.Clear();
            Walker = null;
            travel = -1f;
            ShowWorld();
        }

        /// <summary>Set the high birds here (the film).</summary>
        public void Birds(Vector3 at, float yaw) => creatures.Send(at, yaw);

        private void Flew(Vector3 from)
        {
            if (Walker != null) sounds.Flew(from, Walker.Position, Walker.Yaw);
        }

        private WorldData LoadOrNew()
        {
            try
            {
                WorldData saved = WorldStore.Load(savePath);
                if (saved != null) return saved;
            }
            catch (Exception e) when (!(e is OutOfMemoryException)) // whatever is wrong with it, a new world starts
            {
                // Keep the unreadable file aside, so that saving does not write over it.
                string aside = savePath + ".unreadable";
                Debug.LogWarning($"Could not read the saved world, moving it to {aside}: {e.Message}");
                File.Copy(savePath, aside, true);
            }
            return new WorldData(UnityEngine.Random.Range(1, 100000));
        }

        private void Save()
        {
            saveAt = -1f;
            if (Visiting || Frozen) return;
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(savePath));
                WorldStore.Save(World, savePath);
                WebPage.Flush();
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Debug.LogWarning("Could not save the world: " + e.Message);
            }
        }

        private void OnApplicationQuit()
        {
            brush.End();
            if (Walker != null && !climbing) World.Left = Walker.Leaving;
            Save();
        }

        /// <summary>The tab is being hidden or closed; in a browser there is no other warning.</summary>
        public void PageHidden()
        {
            if (Walker != null && !climbing) World.Left = Walker.Leaving;
            Save();
        }

        private void Update()
        {
            WebPage.Walking(Walker != null && !climbing);
            Keyboard keys = Keyboard.current;
            Mouse mouse = Mouse.current;
            if (keys != null && keys.hKey.wasPressedThisFrame) help = !help;
            if (Visiting && keys != null && keys.kKey.wasPressedThisFrame) WebPage.Keep();
            Time_(keys);
            if (Moving) Travel(keys);
            else if (sleeping >= 0f) Sleep();
            else if (Walker != null) Walk(keys, mouse);
            else Paint(keys, mouse);

            if (!changed.Empty && (!brush.Stroking || Time.time - lastRebuild >= RebuildEvery))
            {
                View.Touch(changed);
                changed = new Area();
                lastRebuild = Time.time;
            }
            bool low = Walker != null;
            Vector3 focus = low ? Walker.Position : Orbit.Target;
            View.Tick(focus, view, low && !Moving, 6, low && Walker.Indoors);
            if (low) life.Tick(World, focus.x, focus.y, focus.z, Mathf.Min(Time.deltaTime, .05f));
            View.Live(life, focus, low);
            View.Things(low ? Walker.Rowing : 0, low ? Walker.Stroke : 0f, low ? Walker.Pull : 0f);
            Ripples();
            Hint(Time.unscaledDeltaTime);
            sounds.Tick(Time.deltaTime, focus, low ? Walker.Yaw : Orbit.Yaw, Walker, life, Atmosphere.Night);
            creatures.Show(low);
            sea.Show(true);
            // From above the gulls are seen too; nobody is down there to scare them.
            if (!low) sea.Tick(World, focus, null, World.Hour, Mathf.Min(Time.deltaTime, .05f), Scenery.Quality.Step, false);
            if (low)
            {
                float step = Mathf.Min(Time.deltaTime, .05f);
                Herd.Hour = World.Hour;
                Herd.Tick(focus, step);
                creatures.Tick(focus, step);
                Vector3? boat = null;
                if (Walker.Rowing > 0)
                {
                    Thing rowed = World.Things[Walker.Rowing - 1];
                    boat = new Vector3(rowed.X, WorldData.WaterLevel, rowed.Z);
                }
                Vector3? call = sea.Tick(World, focus, boat, Herd.Hour, step, Scenery.Quality.Step);
                if (call.HasValue) sounds.Gull(call.Value, focus, Walker.Yaw);
            }
            if (saveAt >= 0f && Time.unscaledTime >= saveAt && !brush.Stroking) Save();
        }

        private void Struck(Vector3 from, float strength)
        {
            bool low = Walker != null;
            sounds.Wave(from, strength, low ? Walker.Position : Orbit.Target, low ? Walker.Yaw : Orbit.Yaw);
        }

        private void OnDestroy() => Spray.Struck -= Struck;

        /// <summary>Rings where the walker wades, the boat and its oars dip, and ducks paddle.</summary>
        private void Ripples()
        {
            float now = Time.time;
            if (Walker != null && now >= nextRing)
            {
                Vector3 at = Walker.Position;
                if (Walker.Rowing > 0)
                {
                    Thing boat = World.Things[Walker.Rowing - 1];
                    Things.Way(boat.Yaw, out float x, out float z);
                    if (Mathf.Abs(Walker.BoatSpeed) > .25f)
                    {
                        // The wake behind, and where the two blades dip.
                        View.Ripple(boat.X - x * 1.7f, boat.Z - z * 1.7f, Mathf.Clamp01(Mathf.Abs(Walker.BoatSpeed)));
                        if (Walker.Stroke < .45f)
                        {
                            View.Ripple(boat.X + z * 2.2f, boat.Z - x * 2.2f, .6f);
                            View.Ripple(boat.X - z * 2.2f, boat.Z + x * 2.2f, .6f);
                        }
                    }
                    nextRing = now + .45f;
                }
                else if (Walker.Grounded && at.y < WorldData.WaterLevel - .02f && (at - lastWade).sqrMagnitude > .1f)
                {
                    View.Ripple(at.x, at.z, .8f);
                    lastWade = at;
                    nextRing = now + .35f;
                }
            }
            if (Walker == null || now < nextDuck) return;
            nextDuck = now + 1.1f;
            foreach (Animal duck in Herd.Animals)
                if (duck.Kind == Kind.Duck && duck.Mood != Mood.Flying)
                    View.Ripple(duck.At.x, duck.At.z, .45f);
        }

        private Vector3 lastWade;

        private void Changed(Area area)
        {
            if (area.Empty) return;
            changed.Add(area);
            saveAt = Time.unscaledTime + SaveAfter;
        }

        private void Paint(Keyboard keys, Mouse mouse)
        {
            if (keys != null) ReadKeys(keys);
            aim = null;
            if (Quiet) aim = Hand;
            else if (mouse != null) ReadMouse(mouse);
            Orbit.Tick(Time.deltaTime);
            Frame();
            if (aim.HasValue && !Shutter)
            {
                ring.Show(World, aim.Value, Brushes.Of(Tool.Kind).Ring(Tool, Radius), .0022f * Orbit.Distance);
            }
            else ring.Hide();
        }

        private void Frame()
        {
            Orbit.Target.y = Mathf.Max(World.Height(Orbit.Target.x, Orbit.Target.z), 0f);
            Orbit.Pose(out Vector3 position, out Quaternion look);
            view.transform.SetPositionAndRotation(position, look);
            view.fieldOfView = OrbitCamera.Field;
            Atmosphere.Fog(1f, Orbit.Distance);
        }

        private void ReadKeys(Keyboard keys)
        {
            if (ShapingKeys(keys)) return;
            if (keys.ctrlKey.isPressed)
            {
                if (keys.zKey.wasPressedThisFrame) Changed(brush.Undo());
                if (keys.yKey.wasPressedThisFrame) Changed(brush.Redo());
                return;
            }
            // The number keys follow the toolbar from the left; the last tool, erase, is E.
            for (int i = 0; i < Tool.Bar.Count - 1; i++)
                if (keys[Key.Digit1 + i].wasPressedThisFrame)
                    // The things key again goes round pier, boat and lighthouse.
                    Tool = Tool.Kind == ToolKind.Thing && Tool.SameButton(Tool.Bar[i])
                        ? Tool.Place(Tool.Built[((int)Tool.Thing + 1) % Tool.Built.Count])
                        : Tool.Bar[i];
            if (Tool.Kind == ToolKind.Thing && keys.qKey.wasPressedThisFrame)
            {
                turn = (turn + (keys.shiftKey.isPressed ? -22.5f : 22.5f)) % 360f;
                brush.Turn = turn;
                Say(ThingRules.Of(Tool.Thing).Name + " turned " + Mathf.RoundToInt(turn) + "°", 1.5f);
            }
            if (keys.eKey.wasPressedThisFrame) Tool = Tool.Erase;
            if (keys.leftBracketKey.wasPressedThisFrame) Radius = Mathf.Max(Painting.MinRadius, Radius / 1.25f);
            if (keys.rightBracketKey.wasPressedThisFrame) Radius = Mathf.Min(Painting.MaxRadius, Radius * 1.25f);
            if (keys.rKey.wasPressedThisFrame)
            {
                brush.End();
                World.Seed = UnityEngine.Random.Range(1, 100000);
                View.Load(World);
                saveAt = Time.unscaledTime + SaveAfter;
            }
            var slide = new Vector2(
                (keys.dKey.isPressed || keys.rightArrowKey.isPressed ? 1 : 0) - (keys.aKey.isPressed || keys.leftArrowKey.isPressed ? 1 : 0),
                (keys.wKey.isPressed || keys.upArrowKey.isPressed ? 1 : 0) - (keys.sKey.isPressed || keys.downArrowKey.isPressed ? 1 : 0));
            if (slide != Vector2.zero) Orbit.Pan(slide * (500f * Time.unscaledDeltaTime));
            if (keys.spaceKey.wasPressedThisFrame || keys.enterKey.wasPressedThisFrame) StepIn(keys.shiftKey.isPressed);
        }

        private void ReadMouse(Mouse mouse)
        {
            Vector2 at = mouse.position.ReadValue();
            Vector2 moved = mouse.delta.ReadValue();
            if (mouse.rightButton.isPressed) Orbit.Turn(moved);
            if (mouse.middleButton.isPressed) Orbit.Pan(-moved);
            float wheel = mouse.scroll.ReadValue().y;
            if (wheel != 0f) Orbit.Zoom(Mathf.Sign(wheel));
            if (Moving) return;

            if (PanelTakes(mouse, at)) return;
            bool onBar = toolbar.Over(at, out Tool picked);
            if (!onBar && OnLand(at, out Vector3 point)) aim = point;
            if (mouse.leftButton.wasPressedThisFrame && !mouse.rightButton.isPressed)
            {
                if (onBar) Tool = picked;
                else if (aim.HasValue)
                {
                    Area made = brush.Begin(Tool, Radius, aim.Value.x, aim.Value.z);
                    if (made.Empty && Tool.Kind == ToolKind.Thing)
                        Say(ThingRules.Of(Tool.Thing).Refusal, 2.5f);
                    Stroke(made, true);
                }
            }
            else if (mouse.leftButton.isPressed && brush.Stroking && aim.HasValue)
                Stroke(brush.Extend(aim.Value.x, aim.Value.z), false);
            if (!mouse.leftButton.isPressed && brush.Stroking) brush.End();
            ShapingMouse(mouse);
        }

        private void Stroke(Area area, bool began)
        {
            if (!area.Empty) sounds.Painted(Tool, began);
            Changed(area);
        }

        /// <summary>Where the pointer's ray first meets the land or the water.</summary>
        public bool OnLand(Vector2 screen, out Vector3 point)
        {
            Ray ray = view.ScreenPointToRay(screen);
            float last = 0f;
            for (float t = 1f; t < 700f; t += Mathf.Max(.8f, t * .006f))
            {
                Vector3 p = ray.GetPoint(t);
                if (p.y <= Mathf.Max(World.Height(p.x, p.z), WorldData.WaterLevel))
                {
                    for (int i = 0; i < 8; i++)
                    {
                        float mid = (last + t) * .5f;
                        p = ray.GetPoint(mid);
                        if (p.y <= Mathf.Max(World.Height(p.x, p.z), WorldData.WaterLevel)) t = mid;
                        else last = mid;
                    }
                    point = ray.GetPoint(t);
                    return new Vector2(point.x, point.z).magnitude <= WorldData.WalkRadius;
                }
                last = t;
            }
            point = default;
            return false;
        }

        /// <summary>Where a tool's icon is on screen, y from the bottom (used to click it in the tour).</summary>
        public Vector2 ToolSpot(Tool tool) => Toolbar.Centre(tool);

        /// <summary>Lay one tool over many spots at once (used to measure a full forest).</summary>
        public void Cover(Tool tool, float radius, float within, float gap)
        {
            for (float x = -within; x <= within; x += gap)
            for (float z = -within; z <= within; z += gap)
            {
                if (x * x + z * z > within * within) continue;
                Changed(brush.Begin(tool, radius, x, z));
                brush.End();
            }
        }

        /// <summary>Show the world as it now is, all at once (scripted pictures).</summary>
        public void ShowWorld()
        {
            View.Load(World);
            View.Finish(Orbit.Target, view, false);
        }

        /// <summary>
        /// Glide down: back to where one left, or (the first time, or with Shift) to the ring, facing
        /// the way the view faced.
        /// </summary>
        public void StepIn(bool atRing = false)
        {
            brush.End();
            Walker = !atRing && World.Left.HasValue
                ? new Explorer(World, World.Left.Value, life)
                : new Explorer(World, aim ?? Orbit.Target, Orbit.Yaw, life);
            ring.Hide();
            Depart(false);
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        public void StepOut()
        {
            if (Walker == null) return;
            World.Left = Walker.Leaving;
            saveAt = Time.unscaledTime;
            Orbit.Place(Walker.Yaw, 34f, 80f, Walker.Position);
            Depart(true);
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        private void Depart(bool up)
        {
            climbing = up;
            travel = 0f;
            fromPosition = view.transform.position;
            fromLook = view.transform.rotation;
            fromField = view.fieldOfView;
        }

        private void Travel(Keyboard keys)
        {
            travel += Time.deltaTime / (climbing ? UpTime : DownTime);
            float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(travel));
            Vector3 to;
            Quaternion look;
            float field;
            if (climbing)
            {
                Orbit.Pose(out to, out look);
                field = OrbitCamera.Field;
            }
            else
            {
                to = Walker.Eye;
                look = Quaternion.Euler(Walker.Pitch, Walker.Yaw, 0);
                field = WalkField;
            }
            // Drop early and level out at the end, so the last metres are a glide over the ground.
            Vector3 position = Vector3.Lerp(fromPosition, to, t);
            position.y = Mathf.Lerp(fromPosition.y, to.y, climbing ? t * t : 1f - (1f - t) * (1f - t));
            position.y = Mathf.Max(position.y, Mathf.Max(World.Height(position.x, position.z), WorldData.WaterLevel) + 1f);
            view.transform.SetPositionAndRotation(position, Quaternion.Slerp(fromLook, look, t));
            view.fieldOfView = Mathf.Lerp(fromField, field, t);
            Atmosphere.Fog(climbing ? t : 1f - t, Vector3.Distance(position, to) + (climbing ? Orbit.Distance * t : 0f));
            if (travel < 1f) return;
            travel = -1f;
            if (climbing) Walker = null;
            else View.Light(Walker.Position);
        }

        private void Walk(Keyboard keys, Mouse mouse)
        {
            if (keys != null && keys.tabKey.wasPressedThisFrame && !Visiting)
            {
                StepOut();
                return;
            }
            if (Drive.HasValue) Walker.Step(Drive.Value, Time.deltaTime);
            else Walker.Tick(keys, mouse, Time.deltaTime);
            if (keys != null && keys.eKey.wasPressedThisFrame) PressE();
            view.transform.SetPositionAndRotation(Walker.Eye, Quaternion.Euler(Walker.Pitch, Walker.Yaw, 0));
            view.fieldOfView = WalkField * Walker.Zoom;
            // Up in the air the fog draws back, so the forest below is still there.
            Vector3 at = Walker.Position;
            float height = at.y - Mathf.Max(World.Height(at.x, at.z), WorldData.WaterLevel);
            Atmosphere.Fog(Mathf.SmoothStep(0f, .8f, (height - 3f) / 30f), 90f);
            if (Time.frameCount % 30 == 0) View.Light(Walker.Position);
            // Remembered while walking too, so that even a game that is killed comes back near here.
            if (Time.unscaledTime >= rememberAt)
            {
                rememberAt = Time.unscaledTime + RememberEvery;
                World.Left = Walker.Leaving;
                saveAt = Time.unscaledTime;
            }
        }

        /// <summary>E: in and out of a boat, else what the cabin offers.</summary>
        public void PressE()
        {
            if (Walker == null) return;
            if (Walker.Rowing > 0)
            {
                if (!Walker.Disembark()) Say("row to the shore or the pier to get out", 2.5f);
                saveAt = Time.unscaledTime + SaveAfter;
            }
            else if (!Walker.Looking(out _).HasValue && Walker.BuildingHint == null && Walker.BoatNear() > 0) Walker.Board(Walker.BoatNear());
            else if (Walker.Act()) GoToSleep();
        }

        /// <summary>A small soft line about what E would do.</summary>
        private void Hint(float delta)
        {
            Cabin cabin = default;
            Spot? spot = Walker != null && !Moving ? Walker.Looking(out cabin) : null;
            bool abed = Walker != null && Walker.Abed && sleeping < 0f;
            if (abed) hint = "E  sleep until morning";
            if (spot.HasValue)
            {
                CabinState state = life.Of(cabin);
                switch (spot.Value.Use)
                {
                    case Use.Door: hint = state.Door.Wanted ? "E  close the door" : "E  open the door"; break;
                    case Use.Armchair: hint = "E  sit by the fire"; break;
                    case Use.Bed: hint = "E  lie down"; break;
                    case Use.Lamp: hint = state.LampOn[spot.Value.Which] ? "E  lamp off" : "E  lamp on"; break;
                    case Use.Fire: hint = "E  add a log"; break;
                }
            }
            bool boat = false;
            string deed = Walker != null && !Moving && !spot.HasValue && !abed ? Walker.BuildingHint : null;
            if (deed != null) hint = deed;
            if (Walker != null && !Moving && !spot.HasValue && !abed && deed == null)
            {
                if (Walker.Rowing > 0)
                {
                    hint = "W S row  ·  A D turn  ·  E get out";
                    boat = true;
                }
                else if (Walker.BoatNear() > 0)
                {
                    hint = "E  row";
                    boat = true;
                }
            }
            hintShown = Mathf.MoveTowards(hintShown, spot.HasValue || abed || boat || deed != null ? 1f : 0f, delta * 3f);
        }

        private void OnGUI()
        {
            if (Walker == null && !Moving) toolbar.Draw(Tool);
            ShapingReadout();
            if (Veil > 0f)
            {
                GUI.color = new Color(.02f, .02f, .06f, Veil);
                GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
                GUI.color = Color.white;
            }
            if (!Quiet && Time.unscaledTime < sayUntil)
            {
                if (small == null) small = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter };
                small.fontSize = Mathf.Max(12, Screen.height / 62);
                small.normal.textColor = new Color(1f, .93f, .82f, Mathf.Clamp01(sayUntil - Time.unscaledTime));
                GUI.Label(new Rect(0, Screen.height * .12f, Screen.width, small.fontSize * 2f), said, small);
            }
            if (hintShown > 0f && !Quiet)
            {
                var style = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = Mathf.Max(12, Screen.height / 62) };
                var where = new Rect(0, Screen.height * .8f, Screen.width, style.fontSize * 2f);
                style.normal.textColor = new Color(.08f, .05f, .12f, .6f * hintShown);
                GUI.Label(new Rect(where.x + 1, where.y + 1, where.width, where.height), hint, style);
                style.normal.textColor = new Color(1f, .93f, .82f, .9f * hintShown);
                GUI.Label(where, hint, style);
            }
            if (!help || Quiet) return;
            int size = Mathf.Max(11, Screen.height / 76);
            if (text == null || text.fontSize != size)
                text = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = size };
            string line = Walker != null
                ? "WASD move, Shift run  ·  Space jump, Shift+Space high  ·  Space again or F flies (Space up, C down)  ·  E uses  ·  " + (Visiting ? VisitHelp : "Tab paints  ·  ") + "T time (hold stops)  ·  M mute, - = volume" + PhotoHelp + "  ·  H hide"
                : "drag paints  ·  [ ] size  ·  , . strength  ·  ; ' cliff height  ·  V kind  ·  right-drag turns  ·  wheel zooms  ·  Q turns a thing  ·  WASD slides  ·  Ctrl+Z / Y  ·  R new seed  ·  "
                    + (World.Left.HasValue ? "Space or Enter steps back in, Shift+Space at the ring" : "Space or Enter steps in") + "  ·  T time  ·  M mute, - = volume" + PhotoHelp + "  ·  H hide";
            var at = new Rect(0, Walker != null ? Screen.height - size * 2.4f : size * .6f, Screen.width, size * 2f);
            text.normal.textColor = new Color(.08f, .05f, .12f, .55f);
            GUI.Label(new Rect(at.x + 1, at.y + 1, at.width, at.height), line, text);
            text.normal.textColor = new Color(1f, .94f, .86f, .8f);
            GUI.Label(at, line, text);
        }
    }
}
