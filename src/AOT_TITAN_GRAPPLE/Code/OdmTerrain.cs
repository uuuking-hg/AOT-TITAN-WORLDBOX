namespace AotWings
{
    internal static class OdmTerrain
    {
        internal const float FireClearance = 1f;

        // Fire and lava belong to the ground plane. Neither is a valid landing
        // site, but a suspended ODM actor can travel above both.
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
