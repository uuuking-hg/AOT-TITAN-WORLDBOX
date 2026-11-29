namespace AotWings
{
// ===== 立体机动的地形判定：哪些格子能飞过、哪些会撞墙。 =====
    internal static class OdmTerrain
    {
        internal const float FireClearance = 1f;

        internal static bool CanTraverse(WorldTile tile, bool flying, float altitude)
        {
            return tile != null && tile.Type != null &&
                ((!tile.Type.lava && !tile.isOnFire()) || flying && altitude >= FireClearance);
        }

        internal static bool OwnsFlight(Actor actor)
        {
            return actor != null && actor.position_height >= FireClearance &&
                (Grapple.OwnsMovement(actor) || Corps.OwnsMovement(actor));
        }
    }
}
