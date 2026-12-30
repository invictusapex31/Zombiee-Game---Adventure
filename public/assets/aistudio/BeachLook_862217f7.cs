// after Shadeland (MIT), src/props/beach.js: the beach finds on stage. Placed shells and driftwood are one thing each;
// the finds that lie by themselves are drawn by BeachFindsView (its own file, in patches).
using UnityEngine;
using Wildbrush.Scenery;
using Wildbrush.World;

namespace Wildbrush.Land
{
    internal sealed class ShellLook : ThingLook
    {
        public override ThingKind Kind => ThingKind.Shell;

        public override void Show(Stage stage, Shown shown, in Thing thing)
        {
            shown.Root.transform.position = new Vector3(thing.X, stage.World.Height(thing.X, thing.Z), thing.Z);
            var m = new SolidMesh();
            int variant = ((thing.Seed % 3) + 3) % 3;
            BeachModels.Add(m, FindKind.Shell, variant, Vector3.zero, thing.Yaw, .3f * thing.Size, BeachFinds.Roll(thing.Seed, 0, 0, 7));
            Mesh mesh = m.Build();
            stage.Own.Add(mesh);
            Kit.Show(shown.Root.transform, "Shell", mesh, stage.Kit.Finds);
        }
    }

    internal sealed class DriftwoodLook : ThingLook
    {
        public override ThingKind Kind => ThingKind.Driftwood;

        public override void Show(Stage stage, Shown shown, in Thing thing)
        {
            shown.Root.transform.position = new Vector3(thing.X, stage.World.Height(thing.X, thing.Z), thing.Z);
            var m = new SolidMesh();
            int variant = ((thing.Seed % 3) + 3) % 3;
            BeachModels.Add(m, FindKind.Driftwood, variant, Vector3.zero, thing.Yaw, thing.Length, BeachFinds.Roll(thing.Seed, 0, 0, 7));
            Mesh mesh = m.Build();
            stage.Own.Add(mesh);
            Kit.Show(shown.Root.transform, "Driftwood", mesh, stage.Kit.Driftwood);
        }
    }
}
