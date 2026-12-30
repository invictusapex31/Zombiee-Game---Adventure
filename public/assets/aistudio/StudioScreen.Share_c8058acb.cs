using UnityEngine;
using Wildbrush.World;
using Wildbrush.Explore;

namespace Wildbrush.Studio
{
    /// <summary>What sharing needs of the screen: a visit, the view to share, and a clean picture.</summary>
    public sealed partial class StudioScreen
    {
        /// <summary>Someone else's world: one walks and flies in it, and nothing is painted or saved.</summary>
        public bool Visiting { get; private set; }
        /// <summary>No more saving: the files on disk are about to be taken from under this world.</summary>
        public bool Frozen { get; set; }
        /// <summary>True while a photo is taken: nothing that helps the painter is in it.</summary>
        public bool Shutter { get; set; }

        private WorldData visit;

        /// <summary>A copy of the world that opens where the player is now, looking the same way.</summary>
        public WorldData Seen()
        {
            WorldData copy = World.Clone();
            if (Walker != null && !climbing) copy.Left = Walker.Leaving;
            else
            {
                Orbit.Pose(out Vector3 eye, out Quaternion look);
                Vector3 angles = look.eulerAngles, at = Orbit.Target;
                copy.Left = Keeping.FromAbove(eye.x, eye.y, eye.z, angles.y, angles.x, at.x, at.y, at.z, Explorer.EyeHeight, 65f);
            }
            return copy;
        }
    }
}
