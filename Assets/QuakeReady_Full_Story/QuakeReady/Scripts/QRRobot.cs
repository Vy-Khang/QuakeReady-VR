using System.Collections;
using UnityEngine;

namespace QuakeReady
{
    // A robot that plays the way out of the school (Act 1) with the player's own keys (QRInput.robot):
    // it walks every corridor and every flight of stairs, takes cover in the aftershocks and does every job.
    // The self test (Tools > QuakeReady > Self Test) uses it to prove that the whole way can be walked and to measure the time.
    // It is not part of the game: nothing makes it unless the test asks for it.
    public class QRRobot : MonoBehaviour
    {
        public string report = "";          // what happened, line by line
        public bool finished, failed;
        public float speedUp = 3f;          // the clock of the game runs this much faster while the robot plays
        public string shotDir;              // pictures of the way go here (empty: none)

        QRPlayer p;
        QRGame g;
        float began, quiet, working;
        int covers;

        void Say(string s) { report += s + "\n"; }

        void Fail(string why)
        {
            if (failed) return;
            failed = true;
            Say("FAIL  " + why + "   (player at " + p.transform.position.ToString("0.0") + ", " + Clock() + ")");
        }

        string Clock() { return (Time.time - began).ToString("0") + " s"; }

        IEnumerator Start()
        {
            p = QRPlayer.Instance;
            g = QRGame.Instance;
            if (p == null || g == null) { failed = true; Say("FAIL  no player or no game in this scene"); finished = true; yield break; }
            QRInput.robot = true;
            p.LookAt(5f);
            Time.timeScale = speedUp;
            began = Time.time;
            yield return Play();
            QRInput.robot = false;
            QRInput.robotMove = Vector2.zero;
            QRInput.robotUse = QRInput.robotCrouch = false;
            Time.timeScale = 1f;
            Say((failed ? "the robot did NOT get out" : "the robot got out") + ": " + Clock() + " after the first earthquake ended;  under cover " + quiet.ToString("0")
                + " s in " + covers + " aftershocks, jobs " + working.ToString("0") + " s, hearts left " + g.hearts);
            finished = true;
        }

        void OnDestroy()
        {
            QRInput.robot = false;
            Time.timeScale = 1f;
        }

        // ------------------------------------------------------------------ the way (floor 10 = the classroom, y = 0; every floor is 3 m lower)
        IEnumerator Play()
        {
            // 10: out of the classroom, round the broken glass, to the east stairs
            yield return Walk(7.7f, -1.2f, 10);
            yield return Walk(8.8f, -2.4f, 10);
            yield return Walk(11.2f, -2.4f, 10);
            yield return Shot("walk_10_corridor", 14f, -1.5f);
            yield return Walk(14f, -1.5f, 10);
            yield return EastStairs(10);
            // 9: smoke (crawl), aftershock 1 (table)
            yield return Shot("walk_09_smoke", 2f, 7f);
            yield return Walk(11.3f, 7.1f, 9);
            yield return Crouch(true);
            yield return Walk(4.8f, 7.1f, 9);
            yield return Crouch(false);
            yield return WestStairs(9);
            // 8: the extinguisher, the fire
            yield return Walk(1.8f, -1f, 8);
            yield return Use("Extinguisher");
            yield return Walk(5.4f, -1.5f, 8);
            yield return Shot("walk_08_fire", 9f, -1.5f);
            yield return Use("Fire");
            yield return Walk(14f, -1.5f, 8);
            yield return EastStairs(8);
            // 7: dark, the live cable, the breaker box, aftershock 2 (inner wall)
            yield return Walk(10.2f, 6.5f, 7);
            yield return Shot("walk_07_cable", 4f, 6.9f);
            yield return Use("Breaker_Lever");
            yield return WestStairs(7);
            // 6: the gas valve, the crawl under the fallen ceiling
            yield return Walk(1.4f, -1f, 6);
            yield return Shot("walk_06_gas", 9f, -1.5f);
            yield return Use("Gas_Valve");
            yield return Walk(7.3f, -1.5f, 6);
            yield return Shot("walk_06_crawl", 12f, -1.5f);
            yield return Crouch(true);
            yield return Walk(12.4f, -1.5f, 6);
            yield return Crouch(false);
            yield return Walk(14f, -1.5f, 6);
            yield return EastStairs(6);
            // 5: rubble, Kai under the locker, aftershock 3 (table), rubble
            yield return Walk(10.9f, 7f, 5);
            yield return Shot("walk_05_rubble", 5f, 6.75f);
            yield return Use("Rubble_A");
            yield return Walk(4.9f, 7.55f, 5);
            yield return Shot("walk_05_kai", 6.6f, 6.1f);
            yield return Use("Fallen_Locker");
            yield return Walk(3.2f, 7.4f, 5);
            yield return Use("Rubble_B");
            yield return WestStairs(5);
            // 4: between the shelves, the first-aid kit, aftershock 4 (inner wall), the teacher, the beam
            yield return Shot("walk_04_shelves", 6f, -1.5f);
            yield return Walk(1.7f, -2.65f, 4);
            yield return Walk(2.75f, -2.65f, 4);
            yield return Walk(2.75f, -0.4f, 4);
            yield return Walk(4.85f, -0.4f, 4);
            yield return Walk(4.85f, -2.65f, 4);
            yield return Walk(6.9f, -2.65f, 4);
            yield return Walk(7.6f, -1f, 4);
            yield return Use("Cross_B");
            yield return Walk(9.4f, -1.3f, 4);
            yield return Shot("walk_04_teacher", 11.5f, -1.2f);
            yield return Use("Injured_Teacher");
            yield return Walk(14f, -1.5f, 4);
            yield return EastStairs(4);
            // 3: smoke (crawl), aftershock 5 (table), the jammed door, rubble
            yield return Shot("walk_03_smoke", 2f, 7f);
            yield return Walk(11.3f, 7.1f, 3);
            yield return Crouch(true);
            yield return Walk(7.45f, 7.1f, 3);
            yield return Crouch(false);
            yield return Walk(6.4f, 7.2f, 3);
            yield return Walk(5.8f, 6.6f, 3);
            yield return Use("Jammed_Door");
            yield return Walk(5.6f, 7.4f, 3);
            yield return Walk(3f, 7.4f, 3);
            yield return Shot("walk_03_rubble", 0f, 6.75f);
            yield return Use("Rubble_C");
            yield return WestStairs(3);
            // 2: the lockers, the crowbar, the fire door, round the glass
            yield return Walk(1.3f, -1.2f, 2);
            yield return Use("Locker_0");
            yield return Walk(2.25f, -1.2f, 2);
            yield return Use("Locker_1");
            yield return Walk(3.2f, -1.2f, 2);
            yield return Use("Locker_2");
            yield return Walk(6.9f, -1.5f, 2);
            yield return Shot("walk_02_door", 9f, -1.5f);
            yield return Use("Fire_Door");
            yield return Walk(9.4f, -0.75f, 2);
            yield return Walk(12.3f, -0.75f, 2);
            yield return Walk(14f, -1f, 2);
            yield return EastStairs(2);
            // 1: out of the door, to the assembly point
            yield return Shot("walk_01_exit", 18f, 7.1f);
            yield return Walk(17.2f, 7.1f, 1);
            yield return Walk(22f, 7f, 1);
            yield return Shot("walk_01_field", 27f, 7f);
            if (!failed && g.phase != QRGame.Phase.Done) yield return Walk(26f, 7f, 1);
            if (!failed && g.phase != QRGame.Phase.Done) Fail("at the assembly point, but the game did not end");
        }

        // from the south corridor up to the top landing, down the flight (it goes north), through the door in its west wall
        // (the last one, 2 > 1: through the door in its east wall)
        IEnumerator EastStairs(int from)
        {
            float t = Time.time;
            yield return Walk(14f, 0.8f, from);
            yield return Walk(14f, 7.1f, from - 1);
            if (from > 2) yield return Walk(11.4f, 7.1f, from - 1);
            if (!failed) Say("   floor " + (from - 1) + " reached after " + Clock() + "   (stairs " + (Time.time - t).ToString("0.0") + " s)");
        }

        // from the north corridor through the door into the west shaft, down the flight (it goes south), out into the south corridor
        IEnumerator WestStairs(int from)
        {
            float t = Time.time;
            yield return Walk(0.9f, 7.25f, from);
            yield return Walk(-2f, 7.25f, from);
            yield return Walk(-2f, 1f, from - 1);
            yield return Walk(-2f, -1.5f, from - 1);
            if (!failed) Say("   floor " + (from - 1) + " reached after " + Clock() + "   (stairs " + (Time.time - t).ToString("0.0") + " s)");
        }

        // ------------------------------------------------------------------ what the robot can do
        IEnumerator Walk(float x, float z, int floor)
        {
            if (failed) yield break;
            Vector3 to = new Vector3(x, 0f, z);
            float best = float.MaxValue, since = Time.time;
            while (true)
            {
                if (g.phase == QRGame.Phase.Done) break;
                if (g.phase != QRGame.Phase.Evacuate) { Fail("the game left the evacuation (phase " + g.phase + ")"); break; }
                if (g.Shaking)
                {
                    if (!p.stayDown) { yield return Cover(); if (failed) break; }
                    else { QRInput.robotMove = Vector2.zero; quiet += Time.deltaTime; yield return null; }
                    best = float.MaxValue;
                    since = Time.time;
                    continue;
                }
                Vector3 d = to - p.transform.position;
                d.y = 0f;
                float dist = d.magnitude;
                if (dist < 0.3f) break;
                p.transform.rotation = Quaternion.LookRotation(d);
                QRInput.robotMove = new Vector2(0f, 1f);
                if (dist < best - 0.05f) { best = dist; since = Time.time; }
                else if (Time.time - since > 5f) { Fail("stuck on the way to (" + x.ToString("0.0") + ", " + z.ToString("0.0") + ") on floor " + floor); break; }
                yield return null;
            }
            QRInput.robotMove = Vector2.zero;
            if (failed || g.phase == QRGame.Phase.Done) yield break;
            float y = p.transform.position.y, want = -3f * (10 - floor);
            if (Mathf.Abs(y - want) > 0.8f) Fail("wrong height " + y.ToString("0.0") + " at (" + x.ToString("0.0") + ", " + z.ToString("0.0") + "): floor " + floor + " is at " + want.ToString("0"));
        }

        // an aftershock: to the nearest table or wall mark, the Use key, and stay there
        IEnumerator Cover()
        {
            float start = Time.time;
            while (g.Shaking && !p.stayDown)
            {
                QRCoverSpot spot = null;
                float near = float.MaxValue;
                foreach (QRInteractable it in QRInteractable.All)
                {
                    var c = it as QRCoverSpot;
                    if (c == null || !c.isActiveAndEnabled) continue;
                    Vector3 d = c.transform.position - p.transform.position;
                    if (Mathf.Abs(d.y) > 1.5f) continue;
                    d.y = 0f;
                    if (d.magnitude < near) { near = d.magnitude; spot = c; }
                }
                if (spot == null) { Fail("an aftershock, and no place to take cover on this floor"); yield break; }
                Vector3 to = spot.transform.position - p.transform.position;
                to.y = 0f;
                if (to.sqrMagnitude > 0.01f) p.transform.rotation = Quaternion.LookRotation(to);
                if (to.magnitude > spot.range - 0.4f) QRInput.robotMove = new Vector2(0f, 1f);
                else
                {
                    QRInput.robotMove = Vector2.zero;
                    QRInput.robotUseFrame = Time.frameCount + 1;
                    yield return null;
                    yield return null;
                }
                if (Time.time - start > 15f) { Fail("could not take cover"); yield break; }
                yield return null;
            }
            QRInput.robotMove = Vector2.zero;
            if (p.stayDown)
            {
                covers++;
                Say("   aftershock " + covers + ": under cover after " + (Time.time - start).ToString("0.0") + " s, hearts " + g.hearts + "   (" + Clock() + ")");
                if (!string.IsNullOrEmpty(shotDir))
                {
                    yield return new WaitForSeconds(4f);
                    quiet += 4f;
                    p.LookAt(-4f);
                    ScreenCapture.CaptureScreenshot(shotDir + "/walk_cover_" + covers + ".png");
                }
            }
        }

        QRInteractable Find(string what)
        {
            QRInteractable best = null;
            float near = float.MaxValue;
            foreach (QRInteractable it in QRInteractable.All)
            {
                if (it == null || !it.isActiveAndEnabled) continue;
                if (it.name != what && (it.transform.parent == null || it.transform.parent.name != what)) continue;
                Vector3 d = it.transform.position - p.transform.position;
                if (Mathf.Abs(d.y) > 2.2f) continue;
                d.y = 0f;
                if (d.magnitude < near) { near = d.magnitude; best = it; }
            }
            return best;
        }

        // look at the thing, press Use and keep it held until the job is done
        IEnumerator Use(string what)
        {
            if (failed || g.phase != QRGame.Phase.Evacuate) yield break;
            while (g.Shaking)
            {
                if (!p.stayDown) { yield return Cover(); if (failed) yield break; }
                else { quiet += Time.deltaTime; yield return null; }
            }
            QRInteractable target = Find(what);
            if (target == null) { Fail("nothing to use that is called " + what); yield break; }
            Vector3 d = target.transform.position - p.transform.position;
            d.y = 0f;
            if (d.magnitude > target.range) { Fail(what + " is too far away to use (" + d.magnitude.ToString("0.0") + " m, reach " + target.range.ToString("0.0") + " m)"); yield break; }
            if (d.sqrMagnitude > 0.01f) p.transform.rotation = Quaternion.LookRotation(d);
            QRInput.robotMove = Vector2.zero;
            yield return null;
            float start = Time.time, press = -10f;
            while (target != null && target.isActiveAndEnabled && target.Available)
            {
                if (Time.time - press > 1.5f) { press = Time.time; QRInput.robotUseFrame = Time.frameCount + 1; }
                QRInput.robotUse = true;
                if (Time.time - start > 30f) { Fail("the job '" + what + "' did not get done in 30 s"); break; }
                yield return null;
                if (g.Shaking)
                {
                    QRInput.robotUse = false;
                    while (g.Shaking)
                    {
                        if (!p.stayDown) { yield return Cover(); if (failed) yield break; }
                        else { quiet += Time.deltaTime; yield return null; }
                    }
                    Say("   (an aftershock stopped the job '" + what + "'; the robot goes back to it)");
                    Vector3 back = target.transform.position - p.transform.position;
                    back.y = 0f;
                    while (!failed && back.magnitude > target.range - 0.5f)
                    {
                        p.transform.rotation = Quaternion.LookRotation(back);
                        QRInput.robotMove = new Vector2(0f, 1f);
                        yield return null;
                        back = target.transform.position - p.transform.position;
                        back.y = 0f;
                        if (Time.time - start > 60f) { Fail("could not go back to '" + what + "'"); break; }
                    }
                    QRInput.robotMove = Vector2.zero;
                    if (back.sqrMagnitude > 0.01f) p.transform.rotation = Quaternion.LookRotation(back);
                    press = -10f;
                }
            }
            QRInput.robotUse = false;
            working += Time.time - start;
            if (!failed) Say("   " + what + ": " + (Time.time - start).ToString("0.0") + " s   (" + Clock() + ")");
        }

        IEnumerator Crouch(bool on)
        {
            if (failed) yield break;
            QRInput.robotCrouch = on;
            yield return new WaitForSeconds(0.5f);
        }

        // a picture of the way, looking toward (x, z)
        IEnumerator Shot(string name, float x, float z)
        {
            if (failed || string.IsNullOrEmpty(shotDir)) yield break;
            Vector3 d = new Vector3(x, 0f, z) - p.transform.position;
            d.y = 0f;
            if (d.sqrMagnitude > 0.01f) p.transform.rotation = Quaternion.LookRotation(d);
            QRInput.robotMove = Vector2.zero;
            p.LookAt(5f);
            yield return null;
            ScreenCapture.CaptureScreenshot(shotDir + "/" + name + ".png");
            yield return null;
            yield return null;
        }
    }
}
