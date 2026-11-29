using System.Collections.Generic;
using UnityEngine;

namespace AotWings
{
    internal static partial class Titans
    {
        private const int CombatCell = 24;
        private static readonly Dictionary<Vector2Int, List<Actor>> HumanCells =
            new Dictionary<Vector2Int, List<Actor>>();
        private static readonly List<List<Actor>> CellBuffers = new List<List<Actor>>();
        private static int cellsUsed;
        private static bool inTitanTick, cellsBuilt, queriedHumans;

        private static int Cell(float position) { return Mathf.FloorToInt(position / CombatCell); }

        // Humans do not run their movement simulation during the titan tick.
        // Humans moved by combat callbacks can cross a cell during this tick.
        internal static void CombatActorMoved(Vector2 from, Vector2 to)
        {
            if(cellsBuilt&&(Cell(from.x)!=Cell(to.x)||Cell(from.y)!=Cell(to.y)))cellsBuilt=false;
        }

        private static void ResetCombatCells()
        {
            HumanCells.Clear();
            for (int i = 0; i < cellsUsed; i++) CellBuffers[i].Clear();
            cellsUsed = 0;
            cellsBuilt = false;
        }

        private static void BuildCombatCells()
        {
            ResetCombatCells();
            foreach (Actor a in World.world.units)
            {
                if (!GroundPrey(a)) continue;
                Vector2Int key = new Vector2Int(Cell(a.current_position.x), Cell(a.current_position.y));
                List<Actor> cell;
                if (!HumanCells.TryGetValue(key, out cell))
                {
                    if (cellsUsed == CellBuffers.Count) CellBuffers.Add(new List<Actor>());
                    cell = CellBuffers[cellsUsed++];
                    HumanCells.Add(key, cell);
                }
                cell.Add(a);
            }
            cellsBuilt = true;
        }

        internal static List<Actor> NearbyCombatActors(TitanState s, Vector2 center, float radius, List<Actor> buffer = null)
        {
            List<Actor> result = buffer ?? s.NearbyActors;
            result.Clear();
            float squared = radius * radius;
            if (Shifters.IsForm(s.Actor))
            {
                foreach (TitanState other in Active)
                    if (other != s && Valid(other) && Hostile(other.Actor) &&
                        (other.Actor.current_position - center).sqrMagnitude <= squared)
                        result.Add(other.Actor);
            }
            else if (!inTitanTick || !queriedHumans)
            {
                // A lone query needs no index. Build it only if other work can reuse it.
                if(inTitanTick)queriedHumans=true;
                foreach (Actor a in World.world.units)
                    if (GroundPrey(a) && (a.current_position - center).sqrMagnitude <= squared)
                        result.Add(a);
            }
            else
            {
                if (!cellsBuilt) BuildCombatCells();
                int highX = Cell(center.x + radius), highY = Cell(center.y + radius);
                int lowY = Cell(center.y - radius);
                for (int x = Cell(center.x - radius); x <= highX; x++)
                    for (int y = lowY; y <= highY; y++)
                    {
                        List<Actor> cell;
                        if (!HumanCells.TryGetValue(new Vector2Int(x, y), out cell)) continue;
                        foreach (Actor a in cell)
                            if ((a.current_position - center).sqrMagnitude <= squared)
                                result.Add(a);
                    }
            }
            return result;
        }
    }
}
