using Wildbrush.World;

namespace Wildbrush.Land
{
    // Single trees, bushes and plants are painted cards, drawn with the rest that grows (Scatter).

    internal sealed class TreeLook : ThingLook
    {
        public override ThingKind Kind => ThingKind.Tree;
        public override bool Staged => false;
    }

    internal sealed class BushLook : ThingLook
    {
        public override ThingKind Kind => ThingKind.Bush;
        public override bool Staged => false;
    }

    internal sealed class PlantLook : ThingLook
    {
        public override ThingKind Kind => ThingKind.Plant;
        public override bool Staged => false;
    }
}
