namespace ElectricRide.Core
{
    /// <summary>
    /// Layer conventions. Vehicles and the player live on the built-in "Ignore Raycast"
    /// layer so that wheel rays and the camera never hit them, while they still collide
    /// physically with the world.
    /// </summary>
    public static class GameLayers
    {
        public const int Default = 0;
        public const int IgnoreRaycast = 2;
        public const int Actors = IgnoreRaycast;

        /// <summary>Everything except actors (player, scooters).</summary>
        public const int WorldMask = ~(1 << IgnoreRaycast);
    }
}
