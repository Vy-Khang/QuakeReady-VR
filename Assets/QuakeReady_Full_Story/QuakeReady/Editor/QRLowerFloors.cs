// QRLowerFloors.cs - Act 1: the way down from the 10th floor.
// The classroom is on the 10th floor (y = 0). Under it: floors 9 to 1, each 3 m lower; the ground is at y = -27.
// Two stair shafts: EAST (x 12..16) with the flights 10>9, 8>7, 6>5, 4>3, 2>1 and WEST (x -4..0) with 9>8, 7>6, 5>4, 3>2.
// So on every floor the player has to cross a corridor to the other stairs, and every corridor has something in the way:
//   9  smoke under the ceiling (crawl), big aftershock 1 (under the table)
//   8  a fire across the corridor: take the extinguisher from the wall and put it out
//   7  a dark floor, a live cable: switch off the power at the breaker box; big aftershock 2 (low beside an inner wall)
//   6  a gas leak: close the valve; then the ceiling has come down: crawl under it
//   5  rubble to clear (hold E), a student under a fallen locker, big aftershock 3, more rubble
//   4  fallen shelves, a teacher with a hurt leg: first-aid kit, bandage, lift the beam together; big aftershock 4
//   3  smoke again, students behind a jammed door, big aftershock 5, rubble
//   2  a jammed fire door: find the crowbar in the lockers, force the door; broken glass after it
//   1  the last stairs (a small aftershock) and the door to the sports field
#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEngine;
using B = global::QuakeReadyBuilder;

namespace QuakeReady
{
    public static class QRLowerFloors
    {
        public const float Drop = 24f;          // the ground lies this much lower than the bottom of the first stairs (8 more floors)

        public class Mats
        {
            public Material step, wall, ceil, floor, frame, glass, steel, red, yellow, green, panel, shards, wood, door, tongue;
        }

        delegate float Along(float s);

        // One straight flight of stairs in a shaft of 4 x 8 m, from the floor at height y down 3 m.
        // north: it goes down toward +z (false: toward -z). doorBottom / doorTop: a door in the west (-1) or east (+1) wall
        // at the bottom or at the top landing (0: none). openTop / openBottom: the shaft is open at that end (a corridor goes on there).
        public static Transform Flight(Transform parent, string name, float x0, float y, bool north, int doorBottom, int doorTop,
                                       bool openTop, bool openBottom, bool roof, Mats m, List<Light> normal, List<Light> emergency)
        {
            Transform st = B.Group(name, parent).transform;
            st.localPosition = new Vector3(0f, y, 0f);
            float xc = x0 + 2f, top = roof ? 3.2f : 3f;
            // s = metres along the shaft, from its high end (0) to its low end (8)
            Along Z = s => north ? s : 8f - s;
            B.Box("Landing_Top", st, new Vector3(xc, -0.1f, Z(0.75f)), new Vector3(4f, 0.2f, 1.5f), m.step);
            B.Box("Under_Landing", st, new Vector3(xc, -1.6f, Z(0.75f)), new Vector3(4f, 2.8f, 1.5f), m.wall);
            for (int i = 0; i < 9; i++)
            {
                float h = -0.3f * (i + 1);
                B.Box("Step_" + i, st, new Vector3(xc, (h - 3f) * 0.5f, Z(1.75f + 0.5f * i)), new Vector3(4f, h + 3f, 0.5f), m.step);
            }
            B.Box("Landing_Bottom", st, new Vector3(xc, -3.1f, Z(7f)), new Vector3(4f, 0.2f, 2f), m.step);
            Side(st, "Wall_West", x0 - 0.1f, Z, doorBottom < 0, doorTop < 0, top, m.wall);
            Side(st, "Wall_East", x0 + 4.1f, Z, doorBottom > 0, doorTop > 0, top, m.wall);
            if (openBottom) B.Box("Wall_Low_End", st, new Vector3(xc, (top - 0.5f) * 0.5f, Z(8.1f)), new Vector3(4.4f, top + 0.5f, 0.2f), m.wall);
            else B.Box("Wall_Low_End", st, new Vector3(xc, (top - 3f) * 0.5f, Z(8.1f)), new Vector3(4.4f, top + 3f, 0.2f), m.wall);
            if (!openTop) B.Box("Wall_High_End", st, new Vector3(xc, top * 0.5f, Z(-0.1f)), new Vector3(4.4f, top, 0.2f), m.wall);
            if (roof) B.Box("Ceiling", st, new Vector3(xc, 3.3f, 4f), new Vector3(4.4f, 0.2f, 8.4f), m.ceil);
            B.Box("Handrail", st, new Vector3(x0 + 0.15f, -0.6f, Z(4f)), new Vector3(0.07f, 0.07f, 5.83f), m.yellow, true, Quaternion.Euler(north ? 30.96f : -30.96f, 0f, 0f));
            normal.Add(B.PointLight(name + "_Light", st, new Vector3(xc, 2.4f, Z(2f)), new Color(1f, 0.97f, 0.9f), 1.3f, 8f));
            emergency.Add(B.PointLight(name + "_Emergency", st, new Vector3(xc, 0.9f, Z(4.5f)), new Color(1f, 0.5f, 0.38f), 0.6f, 10f));
            return st;
        }

        static void Side(Transform st, string name, float x, Along Z, bool holeBottom, bool holeTop, float top, Material wall)
        {
            if (!holeBottom && !holeTop)
            {
                Piece(st, name, x, Z, -0.1f, 8.1f, -3f, top, wall);
                return;
            }
            float a = holeBottom ? 6.4f : 0.1f, b = holeBottom ? 7.8f : 1.4f;       // the door: from a to b along the shaft
            float lo = holeBottom ? -3f : 0f, hi = lo + 2.2f;                        // and from lo to hi in height
            Piece(st, name + "_A", x, Z, -0.1f, a, -3f, top, wall);
            Piece(st, name + "_B", x, Z, b, 8.1f, -3f, top, wall);
            Piece(st, name + "_Over", x, Z, a, b, hi, top, wall);
            if (lo > -3f) Piece(st, name + "_Under", x, Z, a, b, -3f, lo, wall);
        }

        static void Piece(Transform st, string name, float x, Along Z, float s0, float s1, float y0, float y1, Material wall)
        {
            B.Box(name, st, new Vector3(x, (y0 + y1) * 0.5f, Z((s0 + s1) * 0.5f)), new Vector3(0.2f, y1 - y0, s1 - s0), wall);
        }

        // a corridor along the north side of the building (x 0..12, z 5.5..8); the rest of the floor is closed rooms
        static void NorthCorridor(Transform f, Mats m, List<Light> normal, List<Light> emergency, bool dark = false)
        {
            B.Box("Floor", f, new Vector3(6f, -0.1f, 6.75f), new Vector3(12f, 0.2f, 2.9f), m.floor);
            B.Box("Ceiling", f, new Vector3(6f, 2.95f, 6.75f), new Vector3(12f, 0.1f, 2.9f), m.ceil);
            B.WindowWall(f, "Wall_North", 0f, 12f, 8.1f, new[] { 1.6f, 4.4f, 7.2f, 10f }, 1.8f, 1.2f, 2.35f, m.wall, m.frame, m.glass);
            B.Box("Rooms", f, new Vector3(6f, 1.5f, 2.65f), new Vector3(12f, 3f, 5.3f), m.wall);
            B.Box("Rooms_South", f, new Vector3(6f, 1.5f, -1.6f), new Vector3(20.4f, 3f, 3.2f), m.wall);
            for (int i = 0; i < 3; i++)
            {
                B.Box("Door_" + i, f, new Vector3(2.2f + i * 3.6f, 1.05f, 5.33f), new Vector3(0.95f, 2.1f, 0.05f), m.door, false);
                B.Box("Door_Sign_" + i, f, new Vector3(2.2f + i * 3.6f, 2.3f, 5.33f), new Vector3(0.5f, 0.16f, 0.04f), m.steel, false);
            }
            if (dark)
            {
                emergency.Add(B.PointLight("Emergency_0", f, new Vector3(11f, 2.6f, 6.75f), new Color(1f, 0.4f, 0.3f), 0.35f, 6f));
                emergency.Add(B.PointLight("Emergency_1", f, new Vector3(1.2f, 2.6f, 6.75f), new Color(1f, 0.4f, 0.3f), 0.3f, 5f));
                return;
            }
            for (int i = 0; i < 2; i++)
            {
                normal.Add(B.PointLight("Light_" + i, f, new Vector3(3f + i * 6f, 2.6f, 6.75f), new Color(1f, 0.97f, 0.9f), 1.2f, 7f));
                emergency.Add(B.PointLight("Emergency_" + i, f, new Vector3(3f + i * 6f, 2.6f, 6.75f), new Color(1f, 0.5f, 0.38f), 0.5f, 7f));
            }
        }

        // a corridor along the south side (x -4..16, z -3..0), like the one on the 6th floor
        static void SouthCorridor(Transform f, Mats m, List<Light> normal, List<Light> emergency)
        {
            B.Box("Floor", f, new Vector3(6f, -0.1f, -1.5f), new Vector3(20f, 0.2f, 3.2f), m.floor);
            B.Box("Ceiling", f, new Vector3(6f, 2.95f, -1.5f), new Vector3(20f, 0.1f, 3.2f), m.ceil);
            B.WindowWall(f, "Wall_South", -4.2f, 16.2f, -3.1f, new[] { -2.2f, 1.2f, 4.6f, 8f, 11.4f, 14.6f }, 1.8f, 1.2f, 2.35f, m.wall, m.frame, m.glass);
            B.Box("Wall_West", f, new Vector3(-4.1f, 1.5f, -1.5f), new Vector3(0.2f, 3f, 3.4f), m.wall);
            B.Box("Wall_East", f, new Vector3(16.1f, 1.5f, -1.5f), new Vector3(0.2f, 3f, 3.4f), m.wall);
            B.Box("Rooms", f, new Vector3(6f, 1.5f, 4.15f), new Vector3(12f, 3f, 8.1f), m.wall);
            for (int i = 0; i < 3; i++)
            {
                B.Box("Door_" + i, f, new Vector3(4.6f + i * 2.9f, 1.05f, 0.07f), new Vector3(0.95f, 2.1f, 0.05f), m.door, false);
                B.Box("Door_Sign_" + i, f, new Vector3(4.6f + i * 2.9f, 2.3f, 0.07f), new Vector3(0.5f, 0.16f, 0.04f), m.steel, false);
            }
            for (int i = 0; i < 3; i++)
            {
                normal.Add(B.PointLight("Light_" + i, f, new Vector3(-1f + i * 7f, 2.6f, -1.5f), new Color(1f, 0.97f, 0.9f), 1.2f, 7f));
                emergency.Add(B.PointLight("Emergency_" + i, f, new Vector3(-1f + i * 7f, 2.6f, -1.5f), new Color(1f, 0.5f, 0.38f), 0.5f, 7f));
            }
        }

        // a heavy table: the safe place in a corridor when the ground shakes (E puts the player under it)
        static void Table(Transform parent, Vector3 pos, Mats m)
        {
            Transform t = B.Group("Sturdy_Table", parent).transform;
            t.localPosition = pos;
            B.Box("Top", t, new Vector3(0f, 0.99f, 0f), new Vector3(1.9f, 0.07f, 0.95f), m.wood);
            foreach (float sx in new[] { -0.86f, 0.86f })
                foreach (float sz in new[] { -0.4f, 0.4f })
                    B.Box("Leg", t, new Vector3(sx, 0.48f, sz), new Vector3(0.08f, 0.96f, 0.08f), m.wood, false);
            B.Zone("Cover_Zone", t, new Vector3(0f, 0.45f, 0f), new Vector3(1.5f, 0.9f, 0.7f), QRZone.Kind.Cover);
            var spot = t.gameObject.AddComponent<QRCoverSpot>();
            spot.what = "table";
            spot.range = 3.8f;
            B.WorldText(t, "SAFE: under a sturdy table", new Vector3(0f, 1.25f, 0f), Quaternion.identity, 0.02f, new Color(0.6f, 1f, 0.7f), true);
        }

        // a ceiling panel that comes down in aftershock number 'wave', 'at' seconds after it starts
        static void Falling(Transform parent, Vector3 pos, Mats m, int wave, float at)
        {
            GameObject g = B.Box("Falling_Panel", parent, pos, new Vector3(0.6f, 0.05f, 0.6f), m.panel);
            var rb = g.AddComponent<Rigidbody>();
            rb.isKinematic = true;
            rb.useGravity = false;
            rb.mass = 2f;
            var f = g.AddComponent<QRFalling>();
            f.wave = wave;
            f.releaseTime = at;
            g.AddComponent<QRHazard>().reason = "A ceiling panel hit you! In an aftershock: take cover.";
        }

        // something solid nobody sees (it only blocks the way)
        static GameObject Block(Transform parent, Vector3 pos, Vector3 size)
        {
            GameObject g = B.Box("Blocked", parent, pos, size, null);
            Object.DestroyImmediate(g.GetComponent<MeshRenderer>());
            Object.DestroyImmediate(g.GetComponent<MeshFilter>());
            return g;
        }

        static QRTask Task(GameObject on, string title, string doing, string done, float seconds, float range)
        {
            var t = on.AddComponent<QRTask>();
            t.title = title;
            t.doing = doing;
            t.done = done;
            t.seconds = seconds;
            t.range = range;
            return t;
        }

        // a heap of rubble across a corridor that has to be cleared by hand
        static void Rubble(Transform f, string name, Vector3 at, float turn, float across, float seconds = 11f)
        {
            Transform r = B.Group(name, f).transform;
            QRDamage.Heap(r, at, 2.3f, turn, false);
            QRDamage.Heap(r, at + new Vector3(0.3f, 0.5f, 0.1f), 1.5f, turn + 40f, false);
            Block(r, at + Vector3.up * 1.1f, turn > 45f ? new Vector3(1.1f, 2.2f, across) : new Vector3(across, 2.2f, 1.1f));
            var spot = B.Group("Task", r);
            spot.transform.localPosition = at;
            QRTask t = Task(spot, "Clear the rubble", "Clearing the rubble", "The way is free!", seconds, 2.6f);
            t.remove = new[] { r.gameObject };
        }

        // the ground shakes hard when the player walks through here: 6 seconds to get under cover
        static void Shock(Transform f, float x, float z, int wave, float seconds, string hint)
        {
            QRZone s = B.Zone("Aftershock_" + wave, f, new Vector3(x, 1.2f, z), new Vector3(0.6f, 2.4f, 3.2f), QRZone.Kind.BigShock, hint);
            s.seconds = seconds;
            s.wave = wave;
        }

        // where there is no table: low beside an inner wall, away from the windows (E puts the player there)
        static void WallSpot(Transform parent, Vector3 pos, Mats m)
        {
            Transform t = B.Group("Wall_Spot", parent).transform;
            t.localPosition = pos;
            B.Box("Mark", t, new Vector3(0f, 0.012f, 0f), new Vector3(1.3f, 0.01f, 0.8f), m.green, false);
            B.Zone("Cover_Zone", t, new Vector3(0f, 0.5f, 0f), new Vector3(1.5f, 1f, 1f), QRZone.Kind.Cover);
            var spot = t.gameObject.AddComponent<QRCoverSpot>();
            spot.what = "inner wall, away from the windows";
            spot.beside = true;
            spot.range = 3.6f;
            B.WorldText(t, "SAFE: low beside an inner wall", new Vector3(0f, 1.35f, 0f), Quaternion.identity, 0.02f, new Color(0.6f, 1f, 0.7f), true);
        }

        // something dangerous across a corridor (it runs along x): nobody gets past, and touching it hurts. A job takes it away.
        static Transform Barrier(Transform f, string name, float x, float z, float across, string hurt)
        {
            Transform g = B.Group(name, f).transform;
            g.localPosition = new Vector3(x, 0f, z);
            Block(g, new Vector3(0f, 1.2f, 0f), new Vector3(0.5f, 2.4f, across));
            B.Zone("Hurt_Zone", g, new Vector3(0f, 1f, 0f), new Vector3(1.5f, 2f, across), QRZone.Kind.Fire, hurt);
            return g;
        }

        static void Panels(Transform f, Mats m, int wave, float x0, int count, float z)
        {
            for (int i = 0; i < count; i++) Falling(f, new Vector3(x0 + i * 0.9f, 2.84f, z + 0.35f - (i % 2) * 0.6f), m, wave, 6.5f + i * 1.2f);
        }

        static void FloorSign(Transform f, string text, bool north)
        {
            if (north) B.WorldText(f, text, new Vector3(11.3f, 2.3f, 5.34f), Quaternion.Euler(0f, 180f, 0f), 0.06f, Color.white);
            else B.WorldText(f, text, new Vector3(0.6f, 2.3f, 0.05f), Quaternion.identity, 0.06f, Color.white);
        }

        static Transform Floor(Transform env, int number, Mats m, QRScans scans, List<Light> normal, List<Light> emergency, bool dark = false)
        {
            Transform f = B.Group("Floor_" + number, env).transform;
            f.localPosition = new Vector3(0f, -3f * (10 - number), 0f);
            bool north = number % 2 == 1;
            if (north) NorthCorridor(f, m, normal, emergency, dark);
            else SouthCorridor(f, m, normal, emergency);
            QRDamage.Begin(f, scans, "Damage", 17 + number * 13);
            FloorSign(f, number + "F", north);
            return f;
        }

        public static void Build(Transform env, Mats m, QRScans scans, List<Light> normal, List<Light> emergency)
        {
            Material dark = B.Mat("Lower_Dark", new Color(0.07f, 0.07f, 0.08f));
            Material white = B.Mat("Lower_White", new Color(0.93f, 0.93f, 0.9f));
            // ------------------------------------------------ the stairs (the first flight, 10>9, is made by the builder)
            for (int k = 0; k < 4; k++)
            {
                Flight(env, "Stairs_" + (9 - 2 * k) + "_" + (8 - 2 * k), -4f, -3f - 6f * k, false, 0, 1, false, true, k == 0, m, normal, emergency);
                if (k < 3) Flight(env, "Stairs_" + (8 - 2 * k) + "_" + (7 - 2 * k), 12f, -6f - 6f * k, true, -1, 0, true, false, false, m, normal, emergency);
            }
            Transform last = Flight(env, "Stairs_2_1", 12f, -24f, true, 1, 0, true, false, false, m, normal, emergency);
            B.Box("Exit_Sign", last, new Vector3(15.97f, -0.5f, 7.1f), new Vector3(0.04f, 0.25f, 0.8f), m.green, false);
            B.WorldText(last, "EXIT", new Vector3(15.9f, -0.5f, 7.1f), Quaternion.Euler(0f, 90f, 0f), 0.04f, Color.white);
            emergency.Add(B.PointLight("Exit_Glow", last, new Vector3(15.5f, -1.2f, 7.1f), new Color(0.3f, 1f, 0.45f), 0.8f, 4f));
            B.Zone("Aftershock", last, new Vector3(14f, -1.6f, 4.2f), new Vector3(4f, 2.6f, 1.2f), QRZone.Kind.Aftershock);
            B.Zone("Goal_Last", last, new Vector3(14f, 1f, 0.8f), new Vector3(3.8f, 2f, 1.4f), QRZone.Kind.Goal, "The last stairs! The door to the sports field is at the bottom.");
            B.Box("Floor_Sign", last, new Vector3(12.02f, -1.3f, 7.1f), new Vector3(0.03f, 0.3f, 0.5f), m.green, false);
            B.WorldText(last, "1F", new Vector3(12.05f, -1.3f, 7.1f), Quaternion.Euler(0f, -90f, 0f), 0.05f, Color.white);

            // ------------------------------------------------ 9th floor: smoke, big aftershock 1
            Transform f9 = Floor(env, 9, m, scans, normal, emergency);
            B.Zone("Goal", f9, new Vector3(11f, 1f, 6.9f), new Vector3(1f, 2f, 2f), QRZone.Kind.Goal, "9th floor: the stairs below are blocked. Cross the corridor to the WEST stairs. Smoke: stay low!");
            B.Particles("Smoke", f9, new Vector3(7.7f, 2.1f, 6.75f), new Vector3(5.4f, 0.9f, 2.3f), new Color(0.42f, 0.42f, 0.44f, 0.7f), 46f, 6f, 1.7f, 0.15f, -0.02f, true);
            B.Particles("Smoke_Thin", f9, new Vector3(7.7f, 1.45f, 6.75f), new Vector3(5.4f, 0.3f, 2.3f), new Color(0.5f, 0.5f, 0.52f, 0.35f), 14f, 5f, 1.2f, 0.1f, 0f, true);
            B.Zone("Smoke_Zone", f9, new Vector3(7.7f, 1.5f, 6.75f), new Vector3(5.4f, 3f, 2.6f), QRZone.Kind.Smoke);
            Table(f9, new Vector3(2.4f, 0f, 6.25f), m);
            Shock(f9, 4.3f, 6.75f, 1, 20f, "AFTERSHOCK! Drop, cover, hold on: walk to the table ahead and press E to get under it.");
            Panels(f9, m, 1, 1.4f, 5, 6.75f);
            QRDamage.CeilingCrack(f9, new Vector3(3.4f, 2.9f, 6.8f), 2.2f);
            QRDamage.Crack(f9, new Vector3(5.2f, 1.9f, 5.3f), Vector3.forward, 1.5f);

            // ------------------------------------------------ 8th floor: fire, the extinguisher
            Transform f8 = Floor(env, 8, m, scans, normal, emergency);
            B.Zone("Goal", f8, new Vector3(-2f, 1f, -0.9f), new Vector3(3.6f, 2f, 1.4f), QRZone.Kind.Goal, "8th floor: go EAST along the corridor. Fire ahead: take the fire extinguisher from the wall.");
            B.Box("Extinguisher_Board", f8, new Vector3(1.8f, 1.15f, 0.04f), new Vector3(0.55f, 0.9f, 0.04f), m.red, false);
            B.WorldText(f8, "FIRE EXTINGUISHER  滅火器", new Vector3(1.8f, 1.8f, 0.05f), Quaternion.identity, 0.022f, Color.white);
            GameObject ext = B.Prim(PrimitiveType.Cylinder, "Extinguisher", f8, new Vector3(1.8f, 1.05f, -0.14f), Quaternion.identity, new Vector3(0.17f, 0.27f, 0.17f), m.red, false);
            B.Prim(PrimitiveType.Cylinder, "Nozzle", ext.transform, new Vector3(0f, 1.15f, 0f), Quaternion.identity, new Vector3(0.35f, 0.15f, 0.35f), m.steel, false);
            QRTask take = Task(ext, "Take the fire extinguisher", "Taking it", "You have the fire extinguisher. Aim at the base of the fire!", 0f, 2.4f);
            take.gives = "extinguisher";
            take.remove = new[] { ext };
            Transform fire = B.Group("Fire", f8).transform;
            fire.localPosition = new Vector3(7.4f, 0f, -1.5f);
            fire.localRotation = Quaternion.Euler(0f, 90f, 0f);            // its flames stand in a row across the corridor
            var qf = fire.gameObject.AddComponent<QRFire>();
            qf.tongue = m.tongue;
            qf.count = 4;
            qf.spread = 1.25f;
            qf.tall = 2.1f;
            Block(fire, new Vector3(0f, 1.2f, 0f), new Vector3(3.2f, 2.4f, 0.5f));
            B.Zone("Fire_Zone", fire, new Vector3(0f, 1f, 0f), new Vector3(3.2f, 2f, 1.5f), QRZone.Kind.Fire);
            B.Particles("Fire_Smoke", fire, new Vector3(0f, 2.4f, 0f), new Vector3(2.6f, 0.4f, 1.6f), new Color(0.2f, 0.2f, 0.21f, 0.6f), 20f, 4f, 1.4f, 0.4f, -0.05f, true);
            B.Box("Burnt_Floor", f8, new Vector3(7.4f, 0.01f, -1.5f), new Vector3(1.6f, 0.01f, 2.8f), B.Mat("Burnt", new Color(0.08f, 0.07f, 0.07f)), false);
            QRTask put = Task(B.Group("Task", fire), "Put out the fire with the extinguisher", "Spraying the base of the fire", "The fire is out!", 8f, 3.4f);
            put.need = "extinguisher";
            put.needText = "Fire! You need a fire extinguisher (there is one on the wall by the west stairs).";
            put.remove = new[] { fire.gameObject };
            put.goalAfter = "Go on EAST to the stairs";

            // ------------------------------------------------ 7th floor: dark, a live cable, the breaker box, big aftershock 2
            Transform f7 = Floor(env, 7, m, scans, normal, emergency, true);
            B.Zone("Goal", f7, new Vector3(11f, 1f, 6.9f), new Vector3(1f, 2f, 2f), QRZone.Kind.Goal, "7th floor: the lights are out. A cable is hanging down: do not touch it!");
            Transform cable = Barrier(f7, "Live_Cable", 5.4f, 6.75f, 2.9f, "A live cable! Do not touch it. Switch off the power at the breaker box (on the wall behind you).");
            B.Particles("Sparks", cable, new Vector3(0f, 0.7f, 0.2f), new Vector3(0.3f, 0.3f, 1.6f), new Color(1f, 0.9f, 0.5f, 1f), 34f, 0.35f, 0.05f, 2.4f, 1.2f, true);
            B.PointLight("Spark_Light", cable, new Vector3(0f, 1f, 0f), new Color(0.6f, 0.8f, 1f), 1.5f, 5f);
            for (int i = 0; i < 3; i++)
                B.Box("Cable_" + i, f7, new Vector3(5.4f + (i - 1) * 0.12f, 1.75f + i * 0.1f, 5.95f + i * 0.8f), new Vector3(0.035f, 2.3f - i * 0.2f, 0.035f), dark, false, Quaternion.Euler(4f - i * 5f, 0f, -6f + i * 6f));
            QRDamage.CeilingHole(f7, new Vector3(5.4f, 2.9f, 6.7f), 1.5f, 1.6f, -999f, false);
            B.Box("Breaker_Box", f7, new Vector3(10.2f, 1.4f, 5.37f), new Vector3(0.6f, 0.8f, 0.14f), m.steel, false);
            B.Box("Breaker_Sign", f7, new Vector3(10.2f, 1.62f, 5.45f), new Vector3(0.3f, 0.2f, 0.01f), m.yellow, false);
            B.WorldText(f7, "POWER  總開關", new Vector3(10.2f, 1.98f, 5.36f), Quaternion.Euler(0f, 180f, 0f), 0.022f, Color.white);
            GameObject lever = B.Box("Breaker_Lever", f7, new Vector3(10.2f, 1.25f, 5.46f), new Vector3(0.08f, 0.24f, 0.05f), m.red, false);
            QRTask power = Task(lever, "Switch off the power (main breaker)", "Switching off", "The power is off. The cable is safe now.", 6f, 2.3f);
            power.remove = new[] { cable.gameObject };
            power.goalAfter = "Go on WEST to the stairs";
            WallSpot(f7, new Vector3(1.7f, 0f, 5.85f), m);
            Shock(f7, 3.6f, 6.75f, 2, 22f, "AFTERSHOCK! No table here: get down low beside the INNER wall, away from the windows (walk to the green mark, press E).");
            Panels(f7, m, 2, 2.4f, 4, 7.2f);
            QRDamage.Crack(f7, new Vector3(8f, 1.8f, 5.3f), Vector3.forward, 1.6f);

            // ------------------------------------------------ 6th floor: a gas leak, then a crawl under the fallen ceiling
            Transform f6 = Floor(env, 6, m, scans, normal, emergency);
            B.Zone("Goal", f6, new Vector3(-2f, 1f, -0.9f), new Vector3(3.6f, 2f, 1.4f), QRZone.Kind.Goal, "6th floor: it smells of gas. Close the gas valve (red wheel) before you go on.");
            B.Box("Gas_Pipe", f6, new Vector3(3.9f, 2.3f, 0.03f), new Vector3(6.2f, 0.09f, 0.09f), m.yellow, false);
            B.Box("Gas_Pipe_Down", f6, new Vector3(1.4f, 1.8f, 0.03f), new Vector3(0.09f, 1f, 0.09f), m.yellow, false);
            GameObject valve = B.Prim(PrimitiveType.Cylinder, "Gas_Valve", f6, new Vector3(1.4f, 1.3f, -0.07f), Quaternion.Euler(90f, 0f, 0f), new Vector3(0.34f, 0.03f, 0.34f), m.red, false);
            B.WorldText(f6, "GAS  瓦斯總開關", new Vector3(2.1f, 1.45f, 0.09f), Quaternion.identity, 0.022f, Color.white);
            Transform gas = Barrier(f6, "Gas_Leak", 6.4f, -1.5f, 3.2f, "Gas! One spark and it burns. Close the gas valve first (red wheel on the wall by the west stairs).");
            B.Particles("Gas_Jet", gas, new Vector3(0.3f, 1.9f, 1.2f), new Vector3(0.2f, 0.2f, 0.2f), new Color(0.92f, 0.96f, 0.85f, 0.45f), 40f, 1.3f, 0.6f, 2.2f, 0f, true);
            B.Particles("Gas_Cloud", gas, new Vector3(0f, 1.1f, 0f), new Vector3(1.4f, 1.6f, 2.8f), new Color(0.85f, 0.9f, 0.75f, 0.22f), 12f, 4f, 1.6f, 0.1f, 0f, true);
            QRTask shut = Task(valve, "Close the gas valve", "Turning the wheel", "The gas is off. You can go on.", 8f, 2.3f);
            shut.remove = new[] { gas.gameObject };
            shut.goalAfter = "Go on EAST: the ceiling has come down, crawl under it (hold C)";
            Transform low = B.Group("Low_Passage", f6).transform;
            Block(low, new Vector3(9.8f, 1.98f, -1.5f), new Vector3(3.4f, 1.85f, 3.2f));            // 1.05 m of room under it
            for (int i = 0; i < 3; i++)
                B.Box("Slab_" + i, low, new Vector3(8.7f + i * 1.1f, 1.24f + (i % 2) * 0.05f, -1.5f), new Vector3(1.25f, 0.2f, 3.3f), m.ceil, false, Quaternion.Euler(i == 1 ? -5f : 5f, 0f, i == 2 ? -3f : 3f));
            B.Box("Fill", low, new Vector3(9.8f, 2.1f, -1.5f), new Vector3(3.3f, 1.5f, 3.1f), m.wall, false);
            foreach (float fx in new[] { 8.08f, 11.52f })
            {
                float lean = fx < 9f ? -1f : 1f;                // broken slabs lean against both ends of the heap
                B.Box("Leaning_Slab", low, new Vector3(fx, 2f, -0.75f), new Vector3(0.16f, 1.9f, 1.5f), m.ceil, false, Quaternion.Euler(6f, 0f, 13f * lean));
                B.Box("Leaning_Slab", low, new Vector3(fx - 0.05f * lean, 1.9f, -2.3f), new Vector3(0.16f, 1.7f, 1.4f), m.step, false, Quaternion.Euler(-8f, 0f, 19f * lean));
            }
            QRDamage.Heap(low, new Vector3(8.2f, 1.3f, -0.6f), 1.1f, 30f, false);
            QRDamage.Heap(low, new Vector3(11.4f, 1.3f, -2.3f), 1.1f, 110f, false);
            QRDamage.Heap(low, new Vector3(8f, 0f, -2.7f), 0.8f, 70f, false);
            B.Zone("Crawl_Note", low, new Vector3(7.6f, 1f, -1.5f), new Vector3(0.8f, 2f, 3.2f), QRZone.Kind.Note, "The ceiling came down. Get low and crawl under it (hold C).");

            // ------------------------------------------------ 5th floor: rubble, somebody trapped, big aftershock 3
            Transform f5 = Floor(env, 5, m, scans, normal, emergency);
            B.Zone("Goal", f5, new Vector3(11f, 1f, 6.9f), new Vector3(1f, 2f, 2f), QRZone.Kind.Goal, "5th floor: cross to the WEST stairs. Clear the rubble (hold E). Somebody is calling for help!");
            Rubble(f5, "Rubble_A", new Vector3(9.4f, 0f, 6.75f), 90f, 2.9f);
            GameObject kai = B.Person("Trapped_Student", f5, new Vector3(7.15f, 0f, 5.8f), 0f, new Color(0.25f, 0.5f, 0.75f), new Color(0.2f, 0.22f, 0.3f), new Color(0.1f, 0.08f, 0.07f), "Kai: Help! I am stuck!", false, false);
            kai.transform.localScale = new Vector3(1f, 0.5f, 1f);
            Transform locker = B.Group("Fallen_Locker", f5).transform;
            locker.localPosition = new Vector3(6.25f, 0.44f, 6.3f);
            locker.localRotation = Quaternion.Euler(0f, 20f, 78f);
            B.Box("Body", locker, Vector3.zero, new Vector3(0.5f, 1.9f, 0.85f), m.steel);
            foreach (float side in new[] { -1f, 1f })
            {
                B.Box("Seam", locker, new Vector3(0.253f * side, 0f, 0f), new Vector3(0.01f, 1.82f, 0.02f), dark, false);
                B.Box("Edge", locker, new Vector3(0.253f * side, 0.93f, 0f), new Vector3(0.01f, 0.03f, 0.82f), dark, false);
                foreach (float dz in new[] { -0.21f, 0.21f })
                {
                    B.Box("Handle", locker, new Vector3(0.265f * side, 0.15f, dz * 0.4f), new Vector3(0.03f, 0.16f, 0.035f), m.yellow, false);
                    for (int v = 0; v < 4; v++) B.Box("Vent", locker, new Vector3(0.254f * side, 0.78f - v * 0.06f, dz), new Vector3(0.01f, 0.018f, 0.26f), dark, false);
                    B.Box("Name_Card", locker, new Vector3(0.254f * side, 0.45f, dz), new Vector3(0.01f, 0.07f, 0.16f), white, false);
                }
            }
            QRTask free = Task(locker.gameObject, "Lift the locker and free Kai", "Lifting the locker", "Kai is free! He runs ahead to the stairs.  +100", 10f, 2.6f);
            free.rescue = true;
            free.remove = new[] { locker.gameObject, kai };
            Table(f5, new Vector3(4.2f, 0f, 6.25f), m);
            Shock(f5, 7.9f, 6.75f, 3, 22f, "AFTERSHOCK! Drop, cover, hold on: get under the table ahead (walk to it, press E).");
            Panels(f5, m, 3, 3.2f, 6, 6.9f);
            Rubble(f5, "Rubble_B", new Vector3(1.9f, 0f, 6.75f), 90f, 2.9f);
            QRDamage.CeilingHole(f5, new Vector3(9.4f, 2.9f, 6.7f), 1.6f, 1.4f, -999f, false);
            QRDamage.CeilingHole(f5, new Vector3(1.9f, 2.9f, 6.7f), 1.4f, 1.3f, -999f, false);
            QRDamage.Crack(f5, new Vector3(7.4f, 1.8f, 5.3f), Vector3.forward, 1.7f);
            QRDamage.FloorCrack(f5, new Vector3(5f, 0f, 6.9f), 2f);

            // ------------------------------------------------ 4th floor: fallen shelves, a teacher who cannot walk, big aftershock 4
            Transform f4 = Floor(env, 4, m, scans, normal, emergency);
            B.Zone("Goal", f4, new Vector3(-2f, 1f, -0.9f), new Vector3(3.6f, 2f, 1.4f), QRZone.Kind.Goal, "4th floor: find a way between the fallen shelves. A teacher is hurt further on.");
            var rnd = new System.Random(11);
            Color[] books = { new Color(0.7f, 0.2f, 0.18f), new Color(0.2f, 0.4f, 0.7f), new Color(0.25f, 0.55f, 0.3f), new Color(0.85f, 0.7f, 0.25f) };
            for (int i = 0; i < 3; i++)
            {
                bool northSide = i % 2 == 0;                 // the shelf lies against this wall; the gap is on the other side
                float sx = 1.7f + i * 2.1f, sz = northSide ? -0.95f : -2.05f;
                B.Box("Fallen_Shelf_" + i, f4, new Vector3(sx, 0.62f, sz), new Vector3(0.55f, 1.24f, 2.1f), m.wood, true, Quaternion.Euler(0f, northSide ? 7f : -6f, 0f));
                for (int k = 0; k < 3; k++) B.Box("Shelf_Board", f4, new Vector3(sx, 0.3f + k * 0.4f, sz), new Vector3(0.58f, 0.03f, 2.02f), dark, false, Quaternion.Euler(0f, northSide ? 7f : -6f, 0f));
                for (int k = 0; k < 9; k++)
                    B.Box("Book", f4, new Vector3(sx + 0.5f + (float)rnd.NextDouble() * 1.1f, 0.03f, -2.9f + (float)rnd.NextDouble() * 2.8f), new Vector3(0.22f, 0.05f, 0.16f),
                        B.Mat("Book_" + (k % 4), books[k % 4]), false, Quaternion.Euler(0f, (float)rnd.NextDouble() * 180f, 0f));
            }
            B.Box("First_Aid_Box", f4, new Vector3(7.6f, 1.4f, 0.02f), new Vector3(0.5f, 0.5f, 0.16f), white, false);
            B.Box("Cross_A", f4, new Vector3(7.6f, 1.4f, -0.065f), new Vector3(0.3f, 0.09f, 0.01f), m.green, false);
            GameObject cross = B.Box("Cross_B", f4, new Vector3(7.6f, 1.4f, -0.066f), new Vector3(0.09f, 0.3f, 0.01f), m.green, false);
            B.WorldText(f4, "FIRST AID  急救箱", new Vector3(7.6f, 1.8f, 0.09f), Quaternion.identity, 0.022f, Color.white);
            QRTask kit = Task(cross, "Take the first-aid kit", "Taking it", "You have the first-aid kit.", 0f, 2.3f);
            kit.gives = "first-aid kit";
            GameObject chen = B.Person("Injured_Teacher", f4, new Vector3(10.4f, 0f, -0.5f), 180f, new Color(0.75f, 0.45f, 0.5f), new Color(0.25f, 0.25f, 0.3f), new Color(0.12f, 0.09f, 0.08f),
                "Ms. Chen: My leg... I cannot walk.", false, false, true);
            chen.transform.localScale = new Vector3(1f, 0.5f, 1f);
            Transform beam = B.Group("Fallen_Beam", f4).transform;
            beam.localPosition = new Vector3(11.5f, 0f, -1.5f);
            Block(beam, new Vector3(0f, 1.2f, 0f), new Vector3(0.6f, 2.4f, 3.2f));
            B.Box("Beam", beam, new Vector3(0f, 0.85f, 0f), new Vector3(0.32f, 0.32f, 3.5f), m.steel, false, Quaternion.Euler(24f, 6f, 0f));
            B.Box("Panel", beam, new Vector3(-0.1f, 0.9f, 0.5f), new Vector3(0.08f, 1.9f, 1.5f), m.door, false, Quaternion.Euler(0f, 8f, 24f));
            QRDamage.Heap(beam, new Vector3(0.2f, 0f, -1f), 0.9f, 40f, false);
            QRTask aid = Task(chen, "Bandage Ms. Chen's leg", "Pressing on the wound and bandaging it", "Ms. Chen can stand. Together you lift the beam out of the way!  +100", 12f, 2.4f);
            aid.need = "first-aid kit";
            aid.needText = "Ms. Chen's leg is bleeding. You need the first-aid kit (white box on the wall behind you).";
            aid.rescue = true;
            aid.remove = new[] { beam.gameObject, chen };
            aid.goalAfter = "Go on EAST to the stairs";
            WallSpot(f4, new Vector3(9.1f, 0f, -0.45f), m);
            Shock(f4, 8.3f, -1.5f, 4, 22f, "AFTERSHOCK! Get down low beside the INNER wall, away from the windows (green mark, press E).");
            Panels(f4, m, 4, 6.2f, 4, -2.1f);
            QRDamage.CeilingHole(f4, new Vector3(11.5f, 2.9f, -1.5f), 1.6f, 1.8f, -999f, false);

            // ------------------------------------------------ 3rd floor: smoke again, students behind a jammed door, big aftershock 5, rubble
            Transform f3 = Floor(env, 3, m, scans, normal, emergency);
            B.Zone("Goal", f3, new Vector3(11f, 1f, 6.9f), new Vector3(1f, 2f, 2f), QRZone.Kind.Goal, "3rd floor: smoke again, stay low. Somebody is knocking on a door!");
            B.Particles("Smoke", f3, new Vector3(9.4f, 2.1f, 6.75f), new Vector3(3.6f, 0.9f, 2.3f), new Color(0.4f, 0.4f, 0.42f, 0.7f), 34f, 6f, 1.7f, 0.15f, -0.02f, true);
            B.Particles("Smoke_Thin", f3, new Vector3(9.4f, 1.45f, 6.75f), new Vector3(3.6f, 0.3f, 2.3f), new Color(0.5f, 0.5f, 0.52f, 0.35f), 10f, 5f, 1.2f, 0.1f, 0f, true);
            B.Zone("Smoke_Zone", f3, new Vector3(9.4f, 1.5f, 6.75f), new Vector3(3.6f, 3f, 2.6f), QRZone.Kind.Smoke);
            TextMesh knock = B.WorldText(f3, "Help! The door is stuck!", new Vector3(5.8f, 1.5f, 5.42f), Quaternion.Euler(0f, 180f, 0f), 0.03f, new Color(1f, 0.85f, 0.4f));
            GameObject jam = B.Group("Jammed_Door", f3);
            jam.transform.localPosition = new Vector3(5.8f, 0f, 5.6f);
            QRTask kick = Task(jam, "Break the door open (kick next to the lock)", "Kicking the door", "The door is open! Two students run to the stairs.  +100", 10f, 2.2f);
            kick.rescue = true;
            kick.remove = new[] { knock.gameObject };
            Table(f3, new Vector3(3.8f, 0f, 6.25f), m);
            Shock(f3, 7f, 6.75f, 5, 24f, "AFTERSHOCK! The strongest one yet. Get under the table ahead (walk to it, press E).");
            Panels(f3, m, 5, 2.6f, 6, 6.9f);
            Rubble(f3, "Rubble_C", new Vector3(1.7f, 0f, 6.75f), 90f, 2.9f);
            QRDamage.CeilingHole(f3, new Vector3(1.7f, 2.9f, 6.7f), 1.4f, 1.3f, -999f, false);
            QRDamage.Crack(f3, new Vector3(8f, 1.8f, 5.3f), Vector3.forward, 1.7f);

            // ------------------------------------------------ 2nd floor: the jammed fire door, the crowbar
            Transform f2 = Floor(env, 2, m, scans, normal, emergency);
            B.Zone("Goal", f2, new Vector3(-2f, 1f, -0.9f), new Vector3(3.6f, 2f, 1.4f), QRZone.Kind.Goal, "2nd floor: the fire door ahead is jammed. Search the lockers for a tool.");
            string[] found = { "Only old sports shoes.", "Empty.", "You found a crowbar!" };
            for (int i = 0; i < 3; i++)
            {
                GameObject lk = B.Box("Locker_" + i, f2, new Vector3(1.3f + i * 0.95f, 1f, -0.28f), new Vector3(0.85f, 2f, 0.5f), m.steel);
                B.Box("Locker_Handle_" + i, f2, new Vector3(1.55f + i * 0.95f, 1.1f, -0.54f), new Vector3(0.04f, 0.16f, 0.03f), m.yellow, false);
                QRTask search = Task(lk, "Search the locker", "Searching", found[i], 2.5f, 1.7f);
                if (i == 2)
                {
                    search.gives = "crowbar";
                    search.goalAfter = "Force the fire door with the crowbar";
                }
            }
            B.Box("Door_Frame_Top", f2, new Vector3(8.2f, 2.55f, -1.5f), new Vector3(0.3f, 0.7f, 3f), m.wall);
            Transform door = B.Group("Fire_Door", f2).transform;
            door.localPosition = new Vector3(8.2f, 0f, -1.5f);
            B.Box("Leaf_A", door, new Vector3(0f, 1.1f, -0.75f), new Vector3(0.1f, 2.2f, 1.48f), m.steel);
            B.Box("Leaf_B", door, new Vector3(0.05f, 1.1f, 0.75f), new Vector3(0.1f, 2.2f, 1.48f), m.steel, true, Quaternion.Euler(0f, 4f, 0f));
            B.Box("Sign", door, new Vector3(-0.07f, 1.7f, 0f), new Vector3(0.02f, 0.3f, 1.3f), m.red, false);
            B.WorldText(door, "FIRE DOOR  防火門", new Vector3(-0.09f, 1.7f, 0f), Quaternion.Euler(0f, 90f, 0f), 0.024f, Color.white);
            var doorTask = B.Group("Task", door);
            doorTask.transform.localPosition = new Vector3(-0.4f, 0f, 0f);
            QRTask force = Task(doorTask, "Force the door with the crowbar", "Forcing the door", "The door is open!", 9f, 2.4f);
            force.need = "crowbar";
            force.needText = "The fire door is jammed. Find something to force it (search the lockers behind you).";
            force.remove = new[] { door.gameObject };
            force.goalAfter = "Go on EAST to the last stairs";
            var rnd2 = new System.Random(5);
            for (int i = 0; i < 22; i++)
                B.Box("Shard_" + i, f2, new Vector3(10.2f + (float)rnd2.NextDouble() * 1.6f, 0.02f, -2.9f + (float)rnd2.NextDouble() * 1.5f), new Vector3(0.12f, 0.01f, 0.07f), m.shards, false,
                    Quaternion.Euler(0f, (float)rnd2.NextDouble() * 180f, 0f));
            B.Zone("Glass_Zone", f2, new Vector3(11f, 0.6f, -2.15f), new Vector3(1.7f, 1.2f, 1.6f), QRZone.Kind.Glass, "Broken glass! Walk around it.");
            QRDamage.Crack(f2, new Vector3(5f, 1.9f, 0.1f), Vector3.back, 1.6f);
            QRDamage.CeilingCrack(f2, new Vector3(10f, 2.9f, -1.5f), 2.2f);
            QRDamage.Heap(f2, new Vector3(13.5f, 0f, -2.5f), 1.1f, 20f, false);

            // ------------------------------------------------ 1st floor: only the bottom of the east stairs; the rest is closed
            Transform f1 = B.Group("Floor_1", env).transform;
            f1.localPosition = new Vector3(0f, -27f, 0f);
            B.Box("Rooms", f1, new Vector3(3.9f, 1.5f, 2.5f), new Vector3(16.2f, 3f, 11.4f), m.wall);
            B.Box("Rooms_South", f1, new Vector3(14.1f, 1.5f, -1.6f), new Vector3(4.2f, 3f, 3.2f), m.wall);
        }
    }
}
#endif
