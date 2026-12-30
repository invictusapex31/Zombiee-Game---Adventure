using System.Collections.Generic;
using UnityEngine;
using Wildbrush.Scenery;
using Wildbrush.World;

namespace Wildbrush.Land
{
    /// <summary>The placed things on stage; how each kind looks is in its <see cref="ThingLook"/>.</summary>
    public sealed class ThingsView
    {
        private readonly Stage stage = new Stage();
        private readonly Transform root;
        private readonly List<Shown> shown = new List<Shown>();

        public ThingsView(Kit kit, Transform root)
        {
            stage.Kit = kit;
            this.root = root;
        }

        public void Build(WorldData world)
        {
            foreach (Shown s in shown) Object.Destroy(s.Root);
            shown.Clear();
            foreach (Mesh mesh in stage.Own) Object.Destroy(mesh);
            stage.Own.Clear();
            stage.World = world;
            for (int i = 0; i < world.Things.Count; i++)
            {
                Thing t = world.Things[i];
                ThingLook look = ThingLook.Of(t.Kind);
                if (!look.Staged) continue;
                var s = new Shown { At = i, Root = new GameObject(t.Kind.ToString()), Look = look };
                s.Root.transform.SetParent(root, false);
                shown.Add(s);
                s.Look.Show(stage, s, t);
            }
        }

        /// <summary>Once a frame. <paramref name="rowing"/> is the boat being rowed (number plus one).</summary>
        public void Live(WorldData world, int rowing, float stroke, float pull, float beacon)
        {
            Shader.SetGlobalFloat("_Beacon", beacon);
            var moment = new Moment { Rowing = rowing, Stroke = stroke, Pull = pull, Beacon = beacon, Now = Time.time, Coast = world.Coast };
            foreach (Shown s in shown)
                if (s.At < world.Things.Count)
                    s.Look.Live(s, world.Things[s.At], moment);
        }
    }
}
