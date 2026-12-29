namespace Greenbyte.IntegrationTests;

/// <summary>Эталонные решения миссий. Не поставляются клиенту; нужны для проверки, что каждая миссия решаема.</summary>
public static class MissionSolutions
{
    private static string Repeat(int n, string block) => string.Concat(Enumerable.Repeat(block, n));

    public static readonly IReadOnlyDictionary<string, string> All = new Dictionary<string, string>
    {
        ["level-01"] = "Drone.MoveForward();\nDrone.Harvest();\nDrone.MoveForward();\nDrone.Harvest();\n",

        ["level-03"] = "Drone.TurnRight();\n" + Repeat(3, "Drone.MoveForward();\n") + "Drone.Harvest();\n",

        ["level-04"] = "Drone.Plant(\"Carrot\");\n" + Repeat(3, "Drone.Water();\n") + "Drone.Harvest();\n",

        ["level-05"] = "Drone.Plant(\"Wheat\");\nDrone.Water();\nDrone.MoveForward();\n" +
                       "Drone.Plant(\"Wheat\");\nDrone.Water();\nDrone.MoveForward();\n" +
                       "Drone.Plant(\"Wheat\");\nDrone.Water();\n",

        ["level-06"] = "Drone.MoveForward();\nDrone.MoveForward();\nDrone.Harvest();\n" +
                       "Drone.MoveForward();\nDrone.Harvest();\nDrone.MoveForward();\nDrone.Harvest();\n",

        ["level-07"] = Repeat(5, "Drone.MoveForward();\nif (Drone.CanHarvest()) { Drone.Harvest(); }\n"),

        ["level-08"] = Repeat(5, "Drone.MoveForward();\nif (Drone.CanHarvest()) { Drone.Harvest(); } else { Drone.Water(); }\n"),

        ["level-09"] = "ScanInfo cell;\n" +
                       Repeat(6, "Drone.MoveForward();\ncell = Drone.Scan();\nif (cell.Crop == \"Carrot\" && cell.IsRipe) { Drone.Harvest(); }\n"),

        ["level-10"] = "if (Drone.Energy < 12) { Drone.Recharge(); }\n" + Repeat(4, "Drone.MoveForward();\nDrone.Harvest();\n"),

        ["level-11"] = "for (int i = 0; i < 7; i++)\n{\n    Drone.MoveForward();\n    if (Drone.CanHarvest()) { Drone.Harvest(); }\n}\n",

        ["level-12"] = "while (!Drone.CanHarvest()) { Drone.MoveForward(); }\n" +
                       "while (Drone.CanHarvest()) { Drone.Harvest(); Drone.MoveForward(); }\n",

        ["level-13"] = "for (int i = 0; i < 8; i++)\n{\n    Drone.Plant(\"Wheat\");\n    Drone.MoveForward();\n}\n",

        ["level-14"] = """
            bool right = true;
            while (true)
            {
                do { Drone.Plant("Wheat"); } while (Drone.MoveForward());
                if (right) Drone.TurnRight(); else Drone.TurnLeft();
                if (!Drone.MoveForward()) break;
                if (right) Drone.TurnRight(); else Drone.TurnLeft();
                right = !right;
            }
            """,

        ["level-02"] = "for (int i = 0; i < 4; i++) { Drone.MoveForward(); Drone.Harvest(); }\n" +
                       "Drone.MoveForward();\nDrone.Process(); Drone.Process();\n" +
                       "Drone.MoveForward(); Drone.MoveForward();\nDrone.Deposit(); Drone.Deliver();\n",

        ["level-16"] = """
            int collected = 0;
            while (collected < 5)
            {
                Drone.MoveForward();
                if (Drone.CanHarvest()) { Drone.Harvest(); collected++; }
            }
            """,

        ["level-17"] = """
            string crop = "Wheat";
            for (int i = 0; i < 6; i++)
            {
                if (i == 3) { crop = "Carrot"; }
                Drone.Plant(crop);
                Drone.MoveForward();
            }
            """,

        ["level-18"] = """
            string[] crops = { "Wheat", "Carrot", "Potato", "Corn" };
            foreach (string crop in crops)
            {
                Drone.Plant(crop);
                Drone.MoveForward();
            }
            """,

        ["level-19"] = """
            var plan = new Dictionary<string, int> { ["Wheat"] = 2, ["Carrot"] = 3 };
            foreach (var item in plan)
            {
                for (int i = 0; i < item.Value; i++)
                {
                    Drone.Plant(item.Key);
                    Drone.MoveForward();
                }
            }
            """,

        ["level-23"] = """
            var seen = new List<string>();
            while (Drone.MoveForward()) { seen.Add(Drone.Scan().Crop); }
            Drone.TurnRight(); Drone.MoveForward(); Drone.TurnRight();
            for (int i = seen.Count - 1; i >= 0; i--)
            {
                Drone.Plant(seen[i]);
                Drone.MoveForward();
            }
            """,

        ["level-24"] = """
            var seen = new List<string>();
            while (Drone.MoveForward())
            {
                var cell = Drone.Scan();
                if (cell.Crop != null) { seen.Add(cell.Crop); }
            }
            Drone.TurnRight(); Drone.MoveForward(); Drone.TurnRight();
            foreach (var crop in new[] { "Wheat", "Carrot", "Potato", "Corn" })
            {
                if (!seen.Contains(crop)) { Drone.Plant(crop); Drone.MoveForward(); }
            }
            """,

        ["level-20"] = """
            void HarvestRow(int length)
            {
                for (int i = 0; i < length; i++)
                {
                    if (Drone.CanHarvest()) { Drone.Harvest(); }
                    Drone.MoveForward();
                }
            }

            HarvestRow(5);
            Drone.TurnRight(); Drone.MoveForward(); Drone.MoveForward(); Drone.TurnRight();
            HarvestRow(5);
            Drone.TurnLeft(); Drone.MoveForward(); Drone.MoveForward(); Drone.TurnLeft();
            HarvestRow(5);
            """,

        ["level-21"] = """
            int HarvestHere()
            {
                if (Drone.CanHarvest()) { Drone.Harvest(); return 1; }
                return 0;
            }

            int total = 0;
            while (total < 4)
            {
                Drone.MoveForward();
                total += HarvestHere();
            }
            """,

        ["level-22"] = """
            void PlantRow(string crop)
            {
                do { Drone.Plant(crop); } while (Drone.MoveForward());
            }

            PlantRow("Wheat");
            Drone.TurnRight(); Drone.MoveForward(); Drone.TurnRight();
            PlantRow("Carrot");
            """
    };
}
