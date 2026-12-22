using System.Collections;
using UnityEngine;

namespace QuakeReady
{
    // The seven spells of Act 3.  Keys 1-7 or the mouse wheel choose a spell, the left mouse button casts it.
    //   1 Fire        a fireball; sets grass and trees on fire (hold the button to keep shooting)
    //   2 Frost       freezes the ground, puts fires out, stops slimes
    //   3 Thunder     a lightning bolt from the sky
    //   4 Growth      grass and flowers grow back, dead trees come alive, slimes calm down
    //   5 Explosion   magic circles in the sky, then a huge blast that breaks buildings
    //   6 Singularity a black hole that pulls everything in, then throws it out
    //   7 Tornado     a funnel that walks forward and lifts things; over fire it becomes a fire tornado
    public class IsekaiSpells : MonoBehaviour
    {
        public const int Fire = 0, Frost = 1, Thunder = 2, Growth = 3, Boom = 4, Hole = 5, Tornado = 6, Count = 7;

        public static readonly string[] Names = { "FIRE", "FROST", "THUNDER", "GROWTH", "EXPLOSION", "SINGULARITY", "TORNADO" };
        public static readonly Color[] Colors =
        {
            new Color(1f, 0.45f, 0.12f), new Color(0.55f, 0.85f, 1f), new Color(1f, 0.95f, 0.5f), new Color(0.35f, 1f, 0.35f),
            new Color(1f, 0.22f, 0.15f), new Color(0.7f, 0.35f, 1f), new Color(0.6f, 0.95f, 0.9f),
        };
        static readonly float[] Cooldown = { 0.3f, 1.3f, 1.1f, 2.6f, 7f, 8.5f, 12.5f };
        // the figure in the circle of each spell has so many corners; the circle stands at the staff for so many seconds
        static readonly float[] Corners = { 3f, 6f, 4f, 5f, 8f, 7f, 9f };
        static readonly float[] CircleTime = { 0.35f, 1.1f, 0.7f, 2.5f, 3.1f, 6.1f, 11.5f };

        public int current;

        readonly float[] readyAt = new float[Count];
        IsekaiGame game;
        IsekaiWorld world;
        IsekaiStaff staff;
        Transform cam;
        float scrollAt;

        static readonly Color FireA = new Color(1f, 0.4f, 0.1f, 1f), FireB = new Color(1f, 0.85f, 0.3f, 1f);

        public void Init(IsekaiGame g, IsekaiWorld w, IsekaiStaff s, Transform camera)
        {
            game = g;
            world = w;
            staff = s;
            cam = camera;
            Select(0);
        }

        // 0 = ready, 1 = just used
        public float CooldownPart(int spell)
        {
            return Mathf.Clamp01((readyAt[spell] - Time.time) / Cooldown[spell]);
        }

        public void Select(int spell)
        {
            current = Mathf.Clamp(spell, 0, Count - 1);
            if (staff != null) staff.SetColor(Colors[current]);
        }

        void Update()
        {
            if (game == null || world == null || cam == null || !game.CanCast) return;
            int n = QRInput.NumberDown();
            if (n >= 1 && n <= Count) Select(n - 1);
            float sc = QRInput.Scroll();
            if (Mathf.Abs(sc) > 0.01f && Time.time > scrollAt)
            {
                scrollAt = Time.time + 0.12f;
                Select((current + (sc < 0f ? 1 : Count - 1)) % Count);
            }
            bool want = current == Fire ? QRInput.MouseHeld(0) : QRInput.MouseDown(0);
            if (want && Cursor.lockState == CursorLockMode.Locked && Time.time >= readyAt[current]) Cast();
        }

        void Cast()
        {
            readyAt[current] = Time.time + Cooldown[current];
            Vector3 target = Target(current == Boom ? 70f : 45f);
            if (staff != null)
            {
                staff.Kick();
                staff.Circle(current == Fire ? 0.55f : 1f, CircleTime[current], Corners[current]);
            }
            game.OnSpellCast(current);
            switch (current)
            {
                case Fire: StartCoroutine(FireBolt(target)); break;
                case Frost: StartCoroutine(FrostPour(target)); break;
                case Thunder: StartCoroutine(ThunderBolt(target)); break;
                case Growth: StartCoroutine(GrowthBloom(target)); break;
                case Boom: StartCoroutine(Explosion(target)); break;
                case Hole: StartCoroutine(Singularity(target)); break;
                default: StartCoroutine(TornadoRun(target)); break;
            }
        }

        // the point the player is looking at
        Vector3 Target(float range)
        {
            RaycastHit hit;
            if (Physics.Raycast(cam.position, cam.forward, out hit, range, ~0, QueryTriggerInteraction.Ignore)) return hit.point;
            Vector3 p = cam.position + cam.forward * range;
            p.y = 0f;
            return p;
        }

        static Vector3 Ground(Vector3 p) { return new Vector3(p.x, 0f, p.z); }

        bool slowed;        // true while an explosion holds time back for an instant

        void OnDisable()
        {
            if (slowed) Time.timeScale = 1f;
            slowed = false;
            QRMagic.SetHole(Vector3.zero, 0f);
            QRMagic.SetTwist(Vector3.zero, 1f, 0f);
            QRMagic.ScreenOff();
        }

        // ------------------------------------------------------------------ shared pieces of the effects
        // a flat magic circle that turns; it belongs to the caller (destroy the object and 'm')
        static GameObject Circle(Texture tex, Vector3 pos, float size, Color color, float spin, out Material m)
        {
            m = QRFx.Additive(tex, color);
            GameObject g = QRFx.Decal("Magic_Circle", pos, size, m);
            var a = g.AddComponent<QRFxAnim>();
            a.life = 0f;
            a.destroyAtEnd = false;
            a.spin = new Vector3(0f, spin, 0f);
            return g;
        }

        // a magic circle that grows, fades and removes itself
        static void FadingCircle(Texture tex, Vector3 pos, float from, float to, Color c, float life, float spin)
        {
            Material m = QRFx.Additive(tex, c);
            GameObject g = QRFx.Decal("Magic_Circle", pos, from, m);
            var a = g.AddComponent<QRFxAnim>();
            a.life = life;
            a.mat = m;
            a.useScale = true;
            a.scaleFrom = new Vector3(from, 1f, from);
            a.scaleTo = new Vector3(to, 1f, to);
            a.useColor = true;
            a.colFrom = c;
            a.colTo = new Color(c.r, c.g, c.b, 0f);
            a.spin = new Vector3(0f, spin, 0f);
        }

        // a beam of light between two points that fades away
        static void Beam(Vector3 from, Vector3 to, float width, Color c, float life)
        {
            Material m = QRFx.Additive(QRFx.BeamTex, c);
            LineRenderer lr = QRFx.Line("Beam", null, m, width, 2);
            lr.SetPosition(0, from);
            lr.SetPosition(1, to);
            var a = lr.gameObject.AddComponent<QRFxAnim>();
            a.life = life;
            a.mat = m;
            a.useColor = true;
            a.colFrom = c;
            a.colTo = new Color(c.r, c.g, c.b, 0f);
        }

        // a jagged flash of lightning between two points that fades away
        static void Bolt(Vector3 from, Vector3 to, float jitter, float width, Color c, float life, int points)
        {
            Material m = QRFx.Additive(QRFx.BeamTex, c);
            LineRenderer lr = QRFx.Line("Bolt", null, m, width, points);
            for (int i = 0; i < points; i++)
            {
                float k = i / (points - 1f);
                Vector3 p = Vector3.Lerp(from, to, k);
                if (i > 0 && i < points - 1) p += Random.insideUnitSphere * jitter;
                lr.SetPosition(i, p);
            }
            var a = lr.gameObject.AddComponent<QRFxAnim>();
            a.life = life;
            a.mat = m;
            a.useColor = true;
            a.colFrom = c;
            a.colTo = new Color(c.r, c.g, c.b, 0f);
        }

        // a few sparks at the crystal of the staff when a spell leaves it
        void StaffSpark(Color c)
        {
            if (staff == null) return;
            QRFx.Burst(world.motes, staff.Tip, 9, 0.04f, 1.6f, 0.4f, 0.05f, 0.12f, 0.25f, 0.5f, c, Color.white);
        }

        // the glowing scar a spell burns into the ground: cracks full of light that cool down
        static void Scar(Vector3 g, float size, Color c, float life)
        {
            FadingCircle(QRFx.CrackTex, g + Vector3.up * 0.09f, size, size * 1.05f, c, life, 0f);
        }

        // lightning that runs over the ground, away from 'g'
        static void GroundArcs(Vector3 g, int count, float from, float to, Color c, float width)
        {
            for (int i = 0; i < count; i++)
            {
                float a = (i + Random.value) / count * Mathf.PI * 2f;
                var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                Vector3 start = g + dir * Random.Range(0f, 0.6f) + Vector3.up * 0.25f;
                Vector3 end = g + dir * Random.Range(from, to) + Vector3.up * 0.18f;
                Bolt(start, end, 0.45f, width, c, 0.2f, 9);
                if (i % 2 == 0)
                {
                    Vector3 mid = Vector3.Lerp(start, end, Random.Range(0.4f, 0.7f));
                    Vector3 side = Vector3.Cross(Vector3.up, dir) * (Random.value < 0.5f ? 1f : -1f);
                    Bolt(mid, mid + (dir + side).normalized * Random.Range(1.2f, 2.6f), 0.3f, width * 0.6f, c, 0.16f, 6);
                }
            }
        }

        // burning pieces that fly out of a blast in high arcs, each with a tail of fire
        void Meteors(Vector3 from, int count, float speed, Color c)
        {
            Material trail = QRFx.Additive(QRFx.BeamTex, c);
            Material hot = QRFx.Unlit(new Color(1f, 0.86f, 0.55f));
            for (int i = 0; i < count; i++)
            {
                GameObject g = QRFx.Prim(PrimitiveType.Sphere, "Meteor", null, from + Vector3.up * 0.8f, Vector3.one * Random.Range(0.16f, 0.34f), hot);
                var rb = g.AddComponent<Rigidbody>();
                rb.mass = 1f;
                Vector3 d = Random.onUnitSphere;
                d.y = Mathf.Abs(d.y) * 0.9f + 0.45f;
                rb.AddForce(d.normalized * (speed * Random.Range(0.55f, 1f)), ForceMode.VelocityChange);
                var tr = g.AddComponent<TrailRenderer>();
                tr.time = 0.55f;
                tr.startWidth = 0.44f;
                tr.endWidth = 0f;
                tr.endColor = new Color(1f, 1f, 1f, 0f);
                tr.numCapVertices = 2;
                tr.sharedMaterial = trail;
                tr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                tr.receiveShadows = false;
                Destroy(g, Random.Range(1.8f, 2.6f));
            }
            Destroy(trail, 4f);
        }

        // for a moment a column of fire stands where a fire spell hit
        IEnumerator FirePillar(Vector3 pos, float seconds, float wide, float high)
        {
            QRFlame column = QRMagic.Flames(Ground(pos), high * 0.42f, wide * 1.5f, seconds);
            float t = 0f;
            while (t < seconds)
            {
                t += Time.deltaTime;
                if (column == null)
                {
                    for (int i = 0; i < 3; i++)
                    {
                        Vector2 o = Random.insideUnitCircle * wide;
                        QRFx.Emit(world.flames, pos + new Vector3(o.x, Random.Range(0f, 0.4f), o.y), new Vector3(o.x * 0.6f, Random.Range(0.5f, 1f) * high, o.y * 0.6f),
                            Random.Range(1.3f, 2.5f), Random.Range(0.4f, 0.7f), Color.Lerp(FireA, FireB, Random.value));
                    }
                }
                QRFx.Emit(world.motes, pos + Random.insideUnitSphere * wide, new Vector3(Random.Range(-1.5f, 1.5f), Random.Range(3f, 7f), Random.Range(-1.5f, 1.5f)),
                    Random.Range(0.06f, 0.14f), Random.Range(0.8f, 1.6f), new Color(1f, Random.Range(0.45f, 0.8f), 0.15f, 1f));
                yield return null;
            }
        }

        // ------------------------------------------------------------------ 1 FIRE
        IEnumerator FireBolt(Vector3 target)
        {
            Vector3 pos = staff != null ? staff.Tip : cam.position;
            Vector3 vel = (target - pos).normalized * 34f;
            StaffSpark(Colors[Fire]);
            GameObject ball = QRFx.Prim(PrimitiveType.Sphere, "Fireball", null, pos, Vector3.one * 0.3f, QRFx.Unlit(new Color(1f, 0.9f, 0.55f)));
            Light l = ball.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = Colors[Fire];
            l.range = 8f;
            l.intensity = 3.5f;
            l.shadows = LightShadows.None;
            // a shell of fire around the ball, a tail of light behind it, a flash where it leaves the staff
            Material shellM = QRFx.Rim(new Color(1f, 0.5f, 0.12f, 0.95f), 1.5f);
            if (shellM != null) QRFx.Prim(PrimitiveType.Sphere, "Shell", ball.transform, Vector3.zero, Vector3.one * 2.7f, shellM);
            Material tailM = QRFx.Additive(QRFx.BeamTex, new Color(1f, 0.6f, 0.2f, 0.9f));
            var tail = ball.AddComponent<TrailRenderer>();
            tail.time = 0.32f;
            tail.startWidth = 0.75f;
            tail.endWidth = 0f;
            tail.endColor = new Color(1f, 1f, 1f, 0f);
            tail.sharedMaterial = tailM;
            tail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            QRFx.Flash(pos, Colors[Fire], 3f, 7f, 0.18f);
            QRFx.Dome(pos, 0.2f, 1.6f, new Color(1f, 0.6f, 0.2f, 0.9f), 0.2f, 2f);
            bool toon = QRMagic.Has(QRMagic.tongueBase);
            float life = 0f, blobAt = 0.06f;
            bool done = false;
            while (life < 3f && !done)
            {
                float dt = Time.deltaTime;
                life += dt;
                Vector3 step = vel * dt;
                RaycastHit hit;
                if (step.sqrMagnitude > 0f && Physics.Raycast(pos, step.normalized, out hit, step.magnitude + 0.15f, ~0, QueryTriggerInteraction.Ignore))
                {
                    pos = hit.point;
                    done = true;
                }
                else
                {
                    pos += step;
                    vel.y -= 4f * dt;
                    if (pos.y < 0.05f) { pos.y = 0.05f; done = true; }
                    else if (IsekaiEnemy.SlimeNear(pos, 0.3f)) done = true;
                }
                ball.transform.position = pos;
                // the ball burns: small flames stay behind it for a moment, with sparks and thin smoke
                if (toon)
                {
                    if (life >= blobAt)
                    {
                        blobAt = life + 0.04f;
                        QRMagic.Flames(pos + Vector3.down * 0.35f + Random.insideUnitSphere * 0.1f, Random.Range(0.7f, 1.1f), 0.42f, 0.3f);
                    }
                }
                else
                {
                    for (int i = 0; i < 3; i++)
                        QRFx.Emit(world.flames, pos + Random.insideUnitSphere * 0.18f, Random.insideUnitSphere * 0.8f - vel * 0.05f, Random.Range(0.6f, 1.15f), 0.3f, Color.Lerp(FireA, FireB, Random.value));
                }
                QRFx.Emit(world.motes, pos, Random.insideUnitSphere * 2f - vel * 0.06f, Random.Range(0.05f, 0.12f), Random.Range(0.5f, 1f), new Color(1f, 0.6f, 0.15f, 1f));
                QRFx.Emit(world.sparks, pos, Random.insideUnitSphere * 1.5f - vel * 0.1f, Random.Range(0.06f, 0.14f), 0.45f, FireB);
                if (Random.value < 0.4f) QRFx.Emit(world.smoke, pos, Random.insideUnitSphere * 0.3f, Random.Range(0.4f, 0.7f), 0.7f, new Color(0.25f, 0.22f, 0.2f, 0.35f));
                yield return null;
            }
            Destroy(ball);
            if (shellM != null) Destroy(shellM);
            Destroy(tailM);

            Vector3 g = Ground(pos);
            // the hit: a small ball of billows that cools to smoke, flames with a body, the seal of the spell on the ground, sparks
            QRBlast burst = QRMagic.Blast(new Vector3(pos.x, Mathf.Max(pos.y - 0.3f, 0.1f), pos.z), 0.2f, 2.3f, false);
            QRSigil seal = QRMagic.Sigil(g + Vector3.up * 0.14f, 2.7f, new Vector4(3.2f, 1.1f, 0.2f, 1f), Corners[Fire], 0.8f, 0.22f, 1.5f);
            seal.growTo = 3.4f;
            QRFx.Dome(pos + Vector3.up * 0.3f, 0.5f, 7.5f, new Color(1f, 0.55f, 0.15f, 0.9f), 0.35f, 2.2f);
            Scar(g, 5f, new Color(1f, 0.45f, 0.1f, 1f), 2.6f);
            StartCoroutine(FirePillar(pos, 0.7f, 0.7f, 7f));
            QRFx.Burst(world.motes, pos + Vector3.up * 0.5f, 26, 0.5f, 5f, 6f, 0.06f, 0.14f, 0.9f, 1.9f, FireB, new Color(1f, 0.5f, 0.1f));
            world.Ignite(g, 2.3f, 0.85f);
            world.Blast(pos, 3f, 4f);
            IsekaiEnemy.DamageArea(pos, 2.2f, 20f, Fire);
            if (burst == null)
            {
                QRFx.Burst(world.blaze, pos + Vector3.up * 0.4f, 7, 0.4f, 2.5f, 2f, 1.4f, 2.4f, 0.35f, 0.6f, new Color(1f, 0.45f, 0.1f, 0.8f), new Color(1f, 0.8f, 0.3f, 0.8f));
                QRFx.Burst(world.flames, pos, 30, 0.5f, 6f, 5f, 0.9f, 2.2f, 0.4f, 0.8f, FireA, FireB);
                QRFx.Burst(world.smoke, pos + Vector3.up * 0.6f, 5, 0.5f, 1.5f, 2.5f, 1.2f, 2f, 1f, 1.8f, new Color(0.2f, 0.18f, 0.17f, 0.45f), new Color(0.3f, 0.28f, 0.27f, 0.35f));
            }
            QRFx.Burst(world.sparks, pos, 26, 0.3f, 10f, 6f, 0.08f, 0.2f, 0.5f, 1.1f, FireB, Color.white);
            QRFx.Ring(g + Vector3.up * 0.06f, Colors[Fire], 0.6f, 5.5f, 0.35f);
            QRFx.Flash(pos + Vector3.up * 0.5f, Colors[Fire], 6f, 13f, 0.3f);
            game.Shake(0.04f, 0.2f);
        }

        // ------------------------------------------------------------------ 2 FROST
        // cold is poured from the staff: the frost spreads in a growing circle, then ice shoots up
        IEnumerator FrostPour(Vector3 target)
        {
            Vector3 g = Ground(target);
            Color c = Colors[Frost];
            StaffSpark(c);
            Vector3 tip = staff != null ? staff.Tip : cam.position;
            QRStream pour = QRMagic.Stream(staff, tip, target + Vector3.up * 0.25f, 0.035f, 0.95f, 0.5f,
                new Vector4(0.4f, 0.8f, 1.3f, 1f), new Vector4(1.5f, 1.9f, 2.3f, 1f), 1.15f, 1.1f);
            if (pour == null && staff != null) Beam(staff.Tip, target + Vector3.up * 0.3f, 0.5f, new Color(0.75f, 0.92f, 1f, 0.9f), 0.3f);
            // the seal of the spell on the ground: it widens with the frost
            QRSigil seal = QRMagic.Sigil(g + Vector3.up * 0.16f, 1.2f, new Vector4(0.9f, 1.7f, 2.5f, 1f), Corners[Frost], 0.7f, 0.5f, 3f);
            seal.growTo = 6.2f;
            QRFx.Flash(target + Vector3.up, c, 5f, 16f, 0.9f);

            const float pourTime = 0.9f, reach = 4.6f;
            float t = 0f, tickAt = 0f;
            bool hurt = false;
            while (t < pourTime)
            {
                t += Time.deltaTime;
                float k = Mathf.Clamp01(t / pourTime), r = Mathf.Lerp(0.9f, reach, k);
                seal.radius = r + 0.7f;
                if (t >= tickAt)
                {
                    tickAt = t + 0.1f;
                    world.Freeze(g, r);
                }
                if (!hurt && k > 0.35f)
                {
                    hurt = true;
                    IsekaiEnemy.DamageArea(target, reach, 8f, Frost);
                }
                // sparkling cold where the stream lands, and mist that creeps outward over the ground
                for (int i = 0; i < 4; i++)
                {
                    Vector2 o = Random.insideUnitCircle * r;
                    QRFx.Emit(world.snow, g + new Vector3(o.x, Random.Range(0.1f, 0.7f), o.y), new Vector3(o.x * 0.5f, Random.Range(0.4f, 2.2f), o.y * 0.5f),
                        Random.Range(0.12f, 0.32f), Random.Range(0.6f, 1.3f), Color.Lerp(Color.white, c, Random.value));
                }
                if (Random.value < 0.7f)
                {
                    Vector2 o = Random.insideUnitCircle * r;
                    QRFx.Emit(world.smoke, g + new Vector3(o.x, Random.Range(0.2f, 0.8f), o.y), new Vector3(o.x, 0.2f, o.y) * 0.7f, Random.Range(2f, 3.4f), Random.Range(1.3f, 2.4f),
                        new Color(0.85f, 0.95f, 1f, 0.28f));
                }
                yield return null;
            }
            // the cold bites: a dome of cold air, a scar of frost, ice that shoots up ring after ring, snow that keeps falling
            QRFx.Ring(g + Vector3.up * 0.06f, c, 1f, 11f, 0.5f);
            QRFx.Burst(world.snow, target + Vector3.up * 0.5f, 70, 3.5f, 5f, 4f, 0.2f, 0.55f, 0.8f, 1.8f, Color.white, c);
            QRFx.Dome(g + Vector3.up * 0.2f, 1f, 12.5f, new Color(0.6f, 0.9f, 1f, 0.75f), 0.6f, 2.6f);
            Scar(g, 9f, new Color(0.7f, 0.92f, 1f, 0.9f), 3.5f);
            StartCoroutine(IceRings(g));
            StartCoroutine(SnowFall(g, 4.4f, 3.5f));
            game.Shake(0.03f, 0.2f);
        }

        // ice crystals shoot out of the ground: a tall group in the middle, then two rings around it
        IEnumerator IceRings(Vector3 g)
        {
            Color c = Colors[Frost];
            Material ice = QRNature.Leaves(new Color(0.95f, 1.2f, 1.4f), 0f, 0f);
            if (ice == null) ice = QRFx.Unlit(new Color(0.8f, 0.95f, 1f));
            Mesh shard = IsekaiStaff.CrystalMesh();
            float[] radius = { 0f, 2f, 3.7f };
            int[] count = { 4, 9, 14 };
            float[] high = { 3.4f, 2.2f, 1.3f };
            for (int ring = 0; ring < 3; ring++)
            {
                for (int i = 0; i < count[ring]; i++)
                {
                    float a = (i + Random.value * 0.7f) / count[ring] * Mathf.PI * 2f;
                    float r = ring == 0 ? Random.Range(0f, 0.7f) : radius[ring] + Random.Range(-0.45f, 0.45f);
                    var outward = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    float h = high[ring] * Random.Range(0.7f, 1.15f);
                    var spike = new GameObject("Ice_Crystal");
                    spike.transform.position = g + outward * r + Vector3.up * (h * 0.3f);
                    // they lean away from the middle
                    spike.transform.rotation = Quaternion.AngleAxis(Random.Range(6f, 26f) * (ring == 0 ? 0.5f : 1f), Vector3.Cross(Vector3.up, outward)) * Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
                    spike.AddComponent<MeshFilter>().sharedMesh = shard;
                    spike.AddComponent<MeshRenderer>().sharedMaterial = ice;
                    var an = spike.AddComponent<QRFxAnim>();
                    an.life = 0.2f + Random.value * 0.12f;
                    an.useScale = true;
                    an.scaleFrom = Vector3.one * 0.05f;
                    float thick = Random.Range(0.4f, 0.62f) * (ring == 0 ? 1.25f : 1f);
                    an.scaleTo = new Vector3(thick, h, thick);
                    an.destroyAtEnd = false;
                    Destroy(spike, Random.Range(6f, 9f));
                    QRFx.Burst(world.snow, g + outward * r + Vector3.up * 0.2f, 5, 0.3f, 3f, 3f, 0.12f, 0.3f, 0.5f, 1.1f, Color.white, c);
                    QRFx.Emit(world.motes, g + outward * r + Vector3.up * h, new Vector3(0f, 0.6f, 0f), Random.Range(0.25f, 0.5f), Random.Range(0.5f, 0.9f), new Color(0.85f, 0.97f, 1f, 1f));
                }
                if (ring > 0) QRFx.Ring(g + Vector3.up * 0.07f, c, radius[ring] * 2f - 1f, radius[ring] * 2f + 3f, 0.3f);
                game.Shake(0.025f, 0.12f);
                yield return new WaitForSeconds(0.11f);
            }
        }

        // snow keeps falling over the frozen ground
        IEnumerator SnowFall(Vector3 g, float wide, float seconds)
        {
            float t = 0f;
            while (t < seconds)
            {
                t += Time.deltaTime;
                for (int i = 0; i < 3; i++)
                {
                    Vector2 o = Random.insideUnitCircle * wide;
                    QRFx.Emit(world.snow, g + new Vector3(o.x, Random.Range(4.5f, 7f), o.y), new Vector3(Random.Range(-0.4f, 0.4f), Random.Range(-2.2f, -1f), Random.Range(-0.4f, 0.4f)),
                        Random.Range(0.1f, 0.26f), Random.Range(2f, 3f), new Color(0.92f, 0.98f, 1f, 0.9f));
                }
                yield return null;
            }
        }

        // ------------------------------------------------------------------ 3 THUNDER
        IEnumerator ThunderBolt(Vector3 target)
        {
            Vector3 g = Ground(target);
            Color c = Colors[Thunder];
            StaffSpark(c);
            // a dark cloud gathers, a circle marks the place
            Vector3 top = target + new Vector3(Random.Range(-5f, 5f), 38f, Random.Range(-5f, 5f));
            for (int i = 0; i < 16; i++)
                QRFx.Emit(world.smoke, top + new Vector3(Random.Range(-9f, 9f), Random.Range(-1.5f, 2f), Random.Range(-9f, 9f)), Random.insideUnitSphere * 0.6f,
                    Random.Range(8f, 13f), Random.Range(1.6f, 2.6f), new Color(0.16f, 0.17f, 0.22f, 0.55f));
            var gold = new Vector4(2.6f, 2.2f, 0.9f, 1f);
            QRSigil seal = QRMagic.Sigil(g + Vector3.up * 0.14f, 3.4f, gold, Corners[Thunder], 1.4f, 0.2f, 1.3f);
            seal.growTo = 5f;
            QRSigil ringLow = QRMagic.Sigil(g + Vector3.up * 8f, 2.6f, gold, Corners[Thunder], -1.6f, 0.18f, 0f);
            QRSigil ringHigh = QRMagic.Sigil(g + Vector3.up * 15f, 4.2f, gold, Corners[Thunder], 1.2f, 0.2f, 0f);
            // the air charges up: small flashes in the cloud, sparks that crawl over the ground
            QRFx.Flash(top + Vector3.down * 2f, new Color(0.8f, 0.85f, 1f), 5f, 40f, 0.2f);
            GroundArcs(g, 5, 1.5f, 3f, new Color(1f, 0.95f, 0.7f, 0.8f), 0.14f);
            yield return new WaitForSeconds(0.22f);

            // the stroke comes down through the two circles: they flare white, open and are gone
            foreach (QRSigil ring in new[] { ringLow, ringHigh })
            {
                ring.white = 1f;
                ring.power = 1.8f;
                ring.growTo = ring.radius * 1.7f;
                ring.Close(0.35f);
            }
            seal.white = 0.6f;
            QRMagic.Strike(g, top.y, new Vector4(3.4f, 3.1f, 2.2f, 1f), 0.5f);
            QRFx.Flash(target + Vector3.up * 2f, new Color(1f, 1f, 0.9f), 10f, 45f, 0.35f);
            game.Glare(new Color(1f, 1f, 0.92f), 0.55f);
            QRFx.Burst(world.sparks, target + Vector3.up * 0.3f, 60, 0.4f, 13f, 9f, 0.1f, 0.3f, 0.4f, 1f, c, Color.white);
            if (QRMagic.Flames(g, 2.4f, 1f, 0.5f) == null)
                QRFx.Burst(world.flames, target + Vector3.up * 0.3f, 14, 0.6f, 4f, 4f, 0.8f, 1.6f, 0.3f, 0.6f, FireB, Color.white);
            QRFx.Ring(g + Vector3.up * 0.08f, Color.white, 1f, 10f, 0.3f);
            QRFx.Ring(g + Vector3.up * 0.07f, c, 0.5f, 6f, 0.45f);
            // a shell of light, a scar that glows, lightning that runs away over the ground, a pillar of light that lingers
            QRFx.Dome(target + Vector3.up * 0.5f, 1f, 11f, new Color(1f, 0.95f, 0.6f, 0.9f), 0.3f, 2.4f);
            Scar(g, 6.5f, new Color(1f, 0.85f, 0.4f, 1f), 3f);
            GroundArcs(g, 9, 4f, 8.5f, new Color(1f, 0.97f, 0.75f, 1f), 0.24f);
            Beam(top, target, 5f, new Color(1f, 0.9f, 0.5f, 0.3f), 0.55f);
            QRFx.Burst(world.smoke, target + Vector3.up * 0.5f, 6, 0.6f, 2f, 2.5f, 1.4f, 2.4f, 1f, 1.8f, new Color(0.25f, 0.24f, 0.26f, 0.4f), new Color(0.35f, 0.34f, 0.36f, 0.3f));
            world.Ignite(g, 1.7f, 0.9f);
            world.Blast(target, 4.5f, 6f);
            IsekaiEnemy.DamageArea(target, 2.6f, 45f, Thunder);
            game.Shake(0.1f, 0.3f);

            // the bolt flickers five times: a wide glow, a white core and branches; smaller bolts strike around it
            for (int flick = 0; flick < 5; flick++)
            {
                float fade = 1f - flick * 0.17f;
                Bolt(top, target, 1.6f, 1.7f * fade, new Color(1f, 0.9f, 0.45f, 0.55f), 0.09f, 18);
                Bolt(top, target, 1.6f, 0.5f * fade, new Color(1f, 1f, 1f, 1f), 0.09f, 18);
                for (int f = 0; f < 2; f++)
                {
                    Vector3 fork = Vector3.Lerp(top, target, Random.Range(0.25f, 0.7f));
                    Vector3 forkEnd = fork + new Vector3(Random.Range(-9f, 9f), -Random.Range(6f, 12f), Random.Range(-9f, 9f));
                    Bolt(fork, forkEnd, 1f, 0.3f * fade, new Color(1f, 0.97f, 0.8f, 0.9f), 0.09f, 8);
                    if (f == 0) Bolt(forkEnd, forkEnd + new Vector3(Random.Range(-4f, 4f), -Random.Range(3f, 6f), Random.Range(-4f, 4f)), 0.6f, 0.16f * fade, new Color(1f, 0.97f, 0.8f, 0.8f), 0.08f, 6);
                }
                if (flick >= 1 && flick <= 3)
                {
                    Vector2 o = Random.insideUnitCircle.normalized * Random.Range(3f, 7f);
                    Vector3 hit = g + new Vector3(o.x, 0f, o.y);
                    Bolt(top + new Vector3(o.x, 0f, o.y) * 0.5f, hit, 1.1f, 0.5f, new Color(1f, 0.95f, 0.6f, 0.9f), 0.1f, 12);
                    QRFx.Flash(hit + Vector3.up, c, 5f, 14f, 0.2f);
                    QRFx.Burst(world.sparks, hit + Vector3.up * 0.2f, 16, 0.2f, 8f, 6f, 0.08f, 0.22f, 0.3f, 0.8f, c, Color.white);
                    Scar(hit, 2.4f, new Color(1f, 0.85f, 0.4f, 0.9f), 1.8f);
                    world.Ignite(hit, 1f, 0.5f);
                }
                if (flick == 2) GroundArcs(g, 6, 3f, 6f, new Color(1f, 0.97f, 0.75f, 0.9f), 0.16f);
                yield return new WaitForSeconds(0.07f);
            }
        }

        // ------------------------------------------------------------------ 4 GROWTH
        IEnumerator GrowthBloom(Vector3 target)
        {
            Vector3 g = Ground(target);
            Color c = Colors[Growth];
            StaffSpark(c);
            const float pourTime = 2.4f;
            // life is poured from the staff; the seal of the spell widens on the ground
            Vector3 tip = staff != null ? staff.Tip : cam.position;
            QRMagic.Stream(staff, tip, target + Vector3.up * 0.25f, 0.03f, 0.8f, 1.1f, new Vector4(0.25f, 1.1f, 0.2f, 1f), new Vector4(1.3f, 1.9f, 0.6f, 1f), 1f, pourTime + 0.2f);
            QRSigil seal = QRMagic.Sigil(g + Vector3.up * 0.16f, 1.4f, new Vector4(1.3f, 2.1f, 0.6f, 1f), Corners[Growth], 0.5f, 0.6f, pourTime + 1f);
            seal.growTo = 8f;
            QRFx.Ring(g + Vector3.up * 0.1f, new Color(0.8f, 1f, 0.5f, 1f), 1f, 13f, 1.1f);
            QRFx.Flash(g + Vector3.up * 1.5f, c, 5f, 14f, 0.8f);
            QRFx.Dome(g + Vector3.up * 0.3f, 1f, 13.5f, new Color(0.5f, 1f, 0.45f, 0.5f), 1.5f, 3f);
            IsekaiEnemy.DamageArea(target, 5.6f, 0f, Growth);

            float t = 0f, next = 0f;
            while (t < pourTime)
            {
                t += Time.deltaTime;
                seal.radius = Mathf.Lerp(1.4f, 6.4f, t / pourTime);
                // points of light climb up in a spiral
                for (int i = 0; i < 2; i++)
                {
                    float ang = Random.value * Mathf.PI * 2f, rad = Random.Range(0.3f, 5.5f) * Mathf.Clamp01(t / 1.2f + 0.2f);
                    var o = new Vector3(Mathf.Cos(ang) * rad, 0.2f, Mathf.Sin(ang) * rad);
                    QRFx.Emit(world.motes, g + o, Vector3.Cross(Vector3.up, o).normalized * 1.6f + Vector3.up * Random.Range(1.8f, 3.6f),
                        Random.Range(0.12f, 0.3f), Random.Range(1f, 2f), Color.Lerp(c, new Color(1f, 1f, 0.6f), Random.value));
                }
                // three ribbons of petals and light wind up around the middle like a growing vine
                for (int arm = 0; arm < 3; arm++)
                {
                    float ang = t * 3.4f + arm * 2.094f, rad = 1f + t * 1.25f;
                    var at = g + new Vector3(Mathf.Cos(ang) * rad, 0.3f + t * 2.5f, Mathf.Sin(ang) * rad);
                    QRFx.Emit(world.petals, at, new Vector3(Random.Range(-0.3f, 0.3f), Random.Range(0.1f, 0.6f), Random.Range(-0.3f, 0.3f)), Random.Range(0.2f, 0.36f), Random.Range(1f, 1.7f),
                        arm == 0 ? new Color(1f, 0.6f, 0.82f, 0.95f) : (arm == 1 ? new Color(0.5f, 0.95f, 0.4f, 0.95f) : new Color(1f, 0.95f, 0.7f, 0.95f)));
                    QRFx.Emit(world.motes, at, new Vector3(0f, 0.5f, 0f), Random.Range(0.14f, 0.26f), Random.Range(0.6f, 1.1f), new Color(0.8f, 1f, 0.6f, 1f));
                }
                if (t >= next)
                {
                    next += 0.3f;
                    float r = Mathf.Lerp(1.5f, 5.8f, t / pourTime);
                    world.Grow(g, r);
                    // wavering ribbons of green light rise out of the ground; petals and leaves fly up
                    for (int i = 0; i < 3; i++)
                    {
                        Vector2 so = Random.insideUnitCircle * r;
                        Vector3 foot = g + new Vector3(so.x, 0.1f, so.y), head = foot + new Vector3(Random.Range(-1.2f, 1.2f), Random.Range(4f, 7.5f), Random.Range(-1.2f, 1.2f));
                        QRStream ribbon = QRMagic.Stream(null, foot, head, 0.22f, 0.5f, 0f, new Vector4(0.2f, 0.9f, 0.2f, 1f), new Vector4(1.2f, 1.7f, 0.5f, 1f), 0.75f, 1.1f);
                        if (ribbon == null) Beam(foot, head, Random.Range(0.25f, 0.5f), new Color(0.55f, 1f, 0.45f, 0.5f), 0.9f);
                    }
                    for (int i = 0; i < 14; i++)
                    {
                        Vector2 o = Random.insideUnitCircle * r;
                        float pick = Random.value;
                        Color pc = pick < 0.4f ? new Color(1f, 0.65f, 0.85f, 0.95f) : (pick < 0.7f ? new Color(0.55f, 0.95f, 0.4f, 0.95f) : new Color(1f, 0.95f, 0.75f, 0.95f));
                        QRFx.Emit(world.petals, g + new Vector3(o.x, 0.3f, o.y), new Vector3(Random.Range(-0.8f, 0.8f), Random.Range(1.5f, 3.8f), Random.Range(-0.8f, 0.8f)),
                            Random.Range(0.18f, 0.4f), Random.Range(1.4f, 2.8f), pc);
                    }
                }
                yield return null;
            }
            // the last moment: everything is in bloom at once
            seal.white = 0.5f;
            QRFx.Burst(world.petals, g + Vector3.up * 1.6f, 70, 3f, 6f, 5f, 0.2f, 0.45f, 1.6f, 3f, new Color(1f, 0.65f, 0.85f, 0.95f), new Color(1f, 1f, 0.9f, 0.95f));
            QRFx.Burst(world.motes, g + Vector3.up * 2f, 40, 3f, 3f, 3f, 0.12f, 0.3f, 1.2f, 2.4f, c, new Color(1f, 1f, 0.6f));
            QRFx.Ring(g + Vector3.up * 0.1f, new Color(1f, 0.9f, 0.6f, 1f), 2f, 15f, 0.7f);
            QRFx.Dome(g + Vector3.up * 0.3f, 2f, 9f, new Color(1f, 0.95f, 0.6f, 0.6f), 0.6f, 3f);
            QRFx.Flash(g + Vector3.up * 2f, new Color(0.9f, 1f, 0.6f), 5f, 16f, 0.6f);
        }

        // ------------------------------------------------------------------ 5 EXPLOSION
        IEnumerator Explosion(Vector3 target)
        {
            Vector3 g = Ground(target);
            game.SetMood(new Color(1f, 0.3f, 0.22f), 0.75f);
            StaffSpark(Colors[Boom]);

            // It is gathered for some seconds. Circles of runes come one above another in the sky over the place,
            // the seal of the spell widens on the ground, and light is drawn in to a point above the highest circle.
            const float windup = 2.8f, fall = 0.25f;
            float[] heights = { 3.5f, 7.5f, 11.5f, 16f, 21f, 27f };
            float[] radii = { 9f, 4.8f, 7.2f, 3.8f, 11.5f, 3f };
            float[] figure = { 3f, 4f, 6f, 5f, 8f, 3f };
            var discs = new QRSigil[heights.Length];
            var red = new Vector4(2.8f, 0.6f, 0.1f, 1f);
            QRSigil seal = QRMagic.Sigil(g + Vector3.up * 0.2f, 4f, new Vector4(5f, 1.2f, 0.25f, 1f), Corners[Boom], 0.5f, 0.6f, 0f);
            seal.power = 0.3f;
            Vector3 high = g + Vector3.up * 31f;
            GameObject orb = QRFx.Prim(PrimitiveType.Sphere, "Explosion_Orb", null, high, Vector3.one * 0.5f, QRFx.Unlit(new Color(1f, 0.95f, 0.85f)));
            Light ol = orb.AddComponent<Light>();
            ol.type = LightType.Point;
            ol.color = Colors[Boom];
            ol.range = 70f;
            ol.intensity = 0f;
            ol.shadows = LightShadows.None;
            Material haloM = QRFx.Rim(new Color(1f, 0.5f, 0.3f, 0.9f), 1.6f);
            if (haloM != null) QRFx.Prim(PrimitiveType.Sphere, "Halo", orb.transform, Vector3.zero, Vector3.one * 2.6f, haloM);

            float t = 0f;
            while (t < windup)
            {
                t += Time.deltaTime;
                float k = Mathf.Clamp01(t / windup);
                for (int i = 0; i < discs.Length; i++)
                {
                    if (discs[i] != null || k < i * 0.13f) continue;
                    discs[i] = QRMagic.Sigil(g + Vector3.up * heights[i], radii[i], red, figure[i], (i % 2 == 1 ? -1f : 1f) * (0.4f + 0.1f * i), 0.6f, 0f);
                    discs[i].power = 0.95f;
                }
                seal.radius = 4f + 8f * k;
                seal.power = 0.2f + 0.4f * k;
                orb.transform.localScale = Vector3.one * Mathf.Lerp(0.5f, 3.2f, k);
                ol.intensity = k * 6f;
                // light is drawn into the ball
                for (int i = 0; i < 2; i++)
                {
                    Vector3 o = Random.onUnitSphere * Random.Range(7f, 13f);
                    QRFx.Emit(world.motes, high + o, -o * 1.6f, Random.Range(0.3f, 0.7f), 0.55f, Color.Lerp(Colors[Boom], Color.white, Random.value));
                }
                // lightning jumps between the ball and the circles under it
                if (Random.value < Time.deltaTime * 9f)
                {
                    int pick = Random.Range(2, discs.Length);
                    if (discs[pick] != null)
                    {
                        Vector2 rim = Random.insideUnitCircle.normalized * (radii[pick] * 0.9f);
                        Bolt(high, g + Vector3.up * heights[pick] + new Vector3(rim.x, 0f, rim.y), 1.2f, 0.3f, new Color(1f, 0.7f, 0.6f, 0.9f), 0.1f, 10);
                    }
                }
                game.Shake(0.02f + k * 0.03f, 0.1f);
                yield return null;
            }

            // When it is ready it goes by itself: a spark falls through the circles, and each flares white as it passes, opens and is gone.
            Material sparkTail = QRFx.Additive(QRFx.BeamTex, new Color(1f, 0.9f, 0.75f, 1f));
            var tr = orb.AddComponent<TrailRenderer>();
            tr.time = 0.2f;
            tr.startWidth = 1.5f;
            tr.endWidth = 0f;
            tr.endColor = new Color(1f, 1f, 1f, 0f);
            tr.sharedMaterial = sparkTail;
            tr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            t = 0f;
            while (t < fall)
            {
                t += Time.deltaTime;
                Vector3 p = Vector3.Lerp(high, g, Mathf.Clamp01(t / fall));
                orb.transform.position = p;
                orb.transform.localScale = Vector3.one * 1.4f;
                for (int i = 0; i < discs.Length; i++)
                {
                    if (discs[i] == null || p.y > heights[i]) continue;
                    discs[i].white = 1f;
                    discs[i].power = 2f;
                    discs[i].growTo = radii[i] * 1.6f;
                    discs[i].Close(0.32f);
                    discs[i] = null;
                }
                yield return null;
            }
            for (int i = 0; i < discs.Length; i++)
                if (discs[i] != null) discs[i].Close(0.2f);
            Destroy(orb);
            Destroy(sparkTail, 1f);
            if (haloM != null) Destroy(haloM);
            // the seal stays burnt into the ground for a while
            seal.radius = 12f;
            seal.power = 0.7f;
            seal.tint = new Vector4(3.4f, 0.75f, 0.1f, 1f);
            seal.Close(5f);

            Vector3 centre = new Vector3(target.x, Mathf.Max(target.y, 0.5f), target.z);
            // The instant it lands the world is ink: black and white and nothing else, and time all but stops.
            if (QRMagic.picture && QRMagic.Has(QRMagic.screenBase))
            {
                QRMagic.Ink(1f, centre);
                if (Time.timeScale > 0.9f)
                {
                    Time.timeScale = 0.05f;
                    slowed = true;
                }
                yield return new WaitForSecondsRealtime(0.07f);
                QRMagic.Ink(-1f, centre);
                yield return new WaitForSecondsRealtime(0.07f);
                QRMagic.Ink(0f, centre);
                if (slowed) Time.timeScale = 1f;
                slowed = false;
            }

            // Then the fire: one great ball of it, white at first, that climbs, flattens and rolls under at its rim, on a stem,
            // and cools to a crust with fire in its cracks, and at last to smoke (QRMagic.Blast: billows and the ball inside them).
            game.Glare(new Color(1f, 0.96f, 0.86f), 1f);
            game.SetMood(new Color(1f, 0.5f, 0.2f), 0.6f);
            QRBlast fire = QRMagic.Blast(g + Vector3.up * 0.2f, 1f, 1f, true);
            QRFx.Flash(centre + Vector3.up * 3f, new Color(1f, 0.7f, 0.4f), 16f, 90f, 0.9f);
            QRFx.Ring(g + Vector3.up * 0.1f, new Color(1f, 0.75f, 0.45f), 3f, 64f, 0.9f);
            QRFx.Ring(g + Vector3.up * 0.12f, Color.white, 1f, 34f, 0.45f);
            QRFx.Burst(world.sparks, centre + Vector3.up, 140, 2f, 24f, 16f, 0.15f, 0.45f, 0.9f, 2.4f, FireB, Color.white);
            if (fire == null)
            {
                // without the billows shader: burning clouds, tongues of flame, then smoke that climbs like a mushroom
                QRFx.Burst(world.blaze, centre + Vector3.up * 2.5f, 60, 3.5f, 13f, 9f, 5f, 10f, 0.9f, 1.9f, new Color(1f, 0.4f, 0.08f, 0.9f), new Color(1f, 0.8f, 0.3f, 0.9f));
                QRFx.Burst(world.flames, centre + Vector3.up * 2f, 110, 3f, 17f, 13f, 3f, 8f, 0.7f, 1.6f, FireA, FireB);
                StartCoroutine(Mushroom(centre));
                StartCoroutine(FireWave(g, 13.5f, 0.75f));
            }
            // the shock wave (a shell that races outward), burning pieces in the sky, a scar, embers
            QRFx.Dome(centre, 2f, 74f, new Color(1f, 0.7f, 0.4f, 0.9f), 1f, 2.2f);
            QRFx.Dome(centre, 1f, 36f, new Color(1f, 1f, 0.95f, 0.85f), 0.45f, 3.5f);
            Scar(g, 24f, new Color(1f, 0.5f, 0.12f, 1f), 5.5f);
            Meteors(centre, 18, 23f, new Color(1f, 0.55f, 0.15f, 0.9f));
            StartCoroutine(EmberRain(g, 15f, 4.5f));
            world.Scorch(g, 4.5f);
            world.Ignite(g, 9.5f, 0.5f);
            world.Blast(centre, 15f, 14f);
            IsekaiEnemy.DamageArea(centre, 11f, 150f, Boom);
            game.Shake(0.32f, 1.3f);

            yield return new WaitForSeconds(2.6f);
            game.ClearMood();
        }

        // a ring of fire that runs outward over the ground
        IEnumerator FireWave(Vector3 g, float reach, float seconds)
        {
            float t = 0f;
            while (t < seconds)
            {
                t += Time.deltaTime;
                float r = Mathf.Lerp(2f, reach, t / seconds);
                for (int i = 0; i < 9; i++)
                {
                    float a = Random.value * Mathf.PI * 2f;
                    var outward = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    QRFx.Emit(world.flames, g + outward * (r + Random.Range(-0.6f, 0.6f)) + Vector3.up * 0.2f, outward * 3f + Vector3.up * Random.Range(2.5f, 6f),
                        Random.Range(1.8f, 3.4f), Random.Range(0.45f, 0.8f), Color.Lerp(FireA, FireB, Random.value));
                }
                yield return null;
            }
        }

        // glowing ash that comes down for a while after a blast
        IEnumerator EmberRain(Vector3 g, float wide, float seconds)
        {
            float t = 0f;
            while (t < seconds)
            {
                t += Time.deltaTime;
                for (int i = 0; i < 3; i++)
                {
                    Vector2 o = Random.insideUnitCircle * wide;
                    QRFx.Emit(world.motes, g + new Vector3(o.x, Random.Range(7f, 13f), o.y), new Vector3(Random.Range(-0.8f, 0.8f), Random.Range(-4f, -2f), Random.Range(-0.8f, 0.8f)),
                        Random.Range(0.07f, 0.18f), Random.Range(2.2f, 3.4f), new Color(1f, Random.Range(0.35f, 0.7f), 0.1f, 1f));
                }
                yield return null;
            }
        }

        // after a big blast: a column of fire and dark smoke that climbs and spreads out on top
        IEnumerator Mushroom(Vector3 centre)
        {
            float t = 0f, next = 0f;
            while (t < 2.8f)
            {
                t += Time.deltaTime;
                while (t >= next)
                {
                    next += 0.05f;
                    float h = 1.5f + t * 6.5f;
                    float wide = t < 1.6f ? 1.6f + t * 0.8f : 3f + (t - 1.6f) * 5f;
                    Vector2 o = Random.insideUnitCircle * wide;
                    var at = centre + new Vector3(o.x, h + Random.Range(-1f, 1f), o.y);
                    var vel = new Vector3(o.x * 0.5f, Random.Range(2.5f, 5f), o.y * 0.5f);
                    QRFx.Emit(world.smoke, at, vel, Random.Range(5f, 9f), Random.Range(2.4f, 4f), new Color(0.17f, 0.16f, 0.17f, 0.6f));
                    if (t < 1.5f) QRFx.Emit(world.blaze, at, vel * 1.2f, Random.Range(3.5f, 6.5f), Random.Range(0.7f, 1.2f), new Color(1f, 0.45f, 0.1f, 0.7f));
                }
                yield return null;
            }
        }

        // ------------------------------------------------------------------ 6 SINGULARITY
        IEnumerator Singularity(Vector3 target)
        {
            // how high over the place it opens, its radius full grown, the inner and outer edge of its disc (in radii), seconds to shut
            const float height = 8f, fullRadius = 1.7f, inner = 1.35f, discEdge = 4.4f, shutTime = 0.55f, life = 5.5f;
            Vector3 g = Ground(target);
            Vector3 core = new Vector3(target.x, Mathf.Max(target.y, 0f) + height, target.z);
            Color c = Colors[Hole];
            game.SetMood(new Color(0.5f, 0.3f, 0.9f), 0.7f);
            StaffSpark(c);

            // The disc and the band of runes are level with one another, tipped toward whoever opened the hole,
            // so that from there the disc is seen nearly edge-on: a bright line across the dark.
            Vector3 eye = cam.position;
            float hx = core.x - eye.x, hz = core.z - eye.z, hd = Mathf.Max(0.01f, Mathf.Sqrt(hx * hx + hz * hz));
            float tipBy = Mathf.Clamp(0.13f - Mathf.Atan2(core.y - eye.y, hd), -0.6f, 0f);
            Vector3 lean = new Vector3(hx / hd * Mathf.Sin(tipBy), Mathf.Cos(tipBy), hz / hd * Mathf.Sin(tipBy)).normalized;
            Quaternion level = Quaternion.FromToRotation(Vector3.up, lean);

            var holder = new GameObject("Singularity");
            holder.transform.position = core;
            Light l = holder.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = new Color(0.6f, 0.4f, 1f);
            l.range = 34f;
            l.intensity = 0f;
            l.shadows = LightShadows.None;
            Material discM = null, lensM = null;
            GameObject discG = null, lensG = null, ball = null;
            if (QRMagic.Has(QRMagic.discBase))
            {
                discG = QRMagic.Piece("Disc", QRMagic.Quad, QRMagic.discBase, out discM);
                discG.transform.SetParent(holder.transform, false);
                discG.transform.rotation = level;
            }
            if (QRMagic.Has(QRMagic.lensBase))
            {
                lensG = QRMagic.Piece("Lens", QRMagic.Quad, QRMagic.lensBase, out lensM);
                lensG.transform.SetParent(holder.transform, false);
            }
            else ball = QRFx.Prim(PrimitiveType.Sphere, "Ball", holder.transform, Vector3.zero, Vector3.one * 0.2f, QRFx.Unlit(Color.black));
            // runes: a band of them round the disc, and the seal of the spell on the ground under it
            QRSigil band = QRMagic.Sigil(core, 1f, new Vector4(1.5f, 0.8f, 3f, 1f), Corners[Hole], 0.22f, 1.3f, 0f);
            band.inner = 0.69f;
            band.glow = 0.5f;
            band.transform.rotation = level;
            QRSigil seal = QRMagic.Sigil(g + Vector3.up * 0.2f, 6f, new Vector4(1.5f, 0.8f, 3f, 1f), Corners[Hole], -0.4f, 0.8f, 0f);
            // the staff holds it open
            Vector3 tip = staff != null ? staff.Tip : cam.position;
            QRStream tether = QRMagic.Stream(staff, tip, core, 0.02f, 0.3f, 0f, new Vector4(0.8f, 0.4f, 2f, 1f), new Vector4(2.2f, 1.8f, 3f, 1f), 1.3f, life + shutTime);

            float t = 0f, tickAt = 0f, arcAt = 0f, turned = 0f, radius = 0f, startRadius = 0f;
            bool shutting = false;
            while (true)
            {
                float dt = Time.deltaTime;
                t += dt;
                if (!shutting && t >= life)
                {
                    shutting = true;
                    startRadius = radius;
                    t = 0f;
                }
                float k = shutting ? Mathf.Clamp01(t / shutTime) : t / life;
                // it opens from a point and goes on growing for as long as it is held; let go, it falls in on itself
                float opened = shutting ? 1f : 1f - Mathf.Pow(1f - Mathf.Min(1f, t / 0.6f), 3f);
                float size = shutting ? 1f : 0.3f + 0.7f * (1f - Mathf.Exp(-t * 0.5f));
                radius = shutting ? startRadius * Mathf.Max(0.03f, Mathf.Pow(1f - k, 2.2f)) : fullRadius * size * opened;
                float strength = opened * (0.45f + 0.55f * size) * (shutting ? 1f + 2.5f * k : 1f);
                float on = shutting ? 1f - k * k * k : opened;
                turned += dt * (shutting ? 1f + 7f * k : 1f);

                float shown = Mathf.Max(radius, 0.01f);
                if (discG != null)
                {
                    discG.transform.localScale = Vector3.one * shown;
                    discM.SetVector("_Disc", new Vector4(turned, Mathf.Min(1f, on * 1.5f), inner, discEdge));
                }
                if (lensG != null)
                {
                    lensG.transform.localScale = Vector3.one * shown;
                    lensM.SetVector("_Lens", new Vector4(QRMagic.picture ? 1f : 0f, Mathf.Min(1.6f, strength) * Mathf.Clamp01(on * 2f), 0f, 0f));
                }
                if (ball != null) ball.transform.localScale = Vector3.one * (shown * 2f);
                band.radius = discEdge * shown / 0.69f;
                band.power = on;
                seal.radius = 6f + 2.6f * radius;
                seal.power = 0.75f * on;
                l.intensity = 5f * on;
                QRMagic.SetHole(core, Mathf.Min(1.6f, strength));
                if (shutting) QRMagic.Draw(0.4f * k * k, core);        // as it shuts, the whole picture is drawn toward it

                // everything goes to it: light winds in along the disc, leaves are torn off the ground
                for (int arm = 0; arm < 3; arm++)
                {
                    float r = Random.Range(2f, 7.5f), ang = turned * 2.6f + arm * 2.094f + r * 0.45f;
                    Vector3 o = level * new Vector3(Mathf.Cos(ang) * r, 0f, Mathf.Sin(ang) * r);
                    Vector3 v = Vector3.Cross(lean, o).normalized * 6f - o.normalized * 2.5f;
                    QRFx.Emit(world.motes, core + o, v, Random.Range(0.16f, 0.4f), 0.6f, Color.Lerp(new Color(0.8f, 0.5f, 1f), Color.white, Random.value * 0.6f));
                }
                if (Random.value < 0.6f)
                {
                    float a = Random.value * Mathf.PI * 2f, r = Random.Range(3f, 9f);
                    var foot = g + new Vector3(Mathf.Cos(a) * r, 0.2f, Mathf.Sin(a) * r);
                    Vector3 to = (core - foot).normalized;
                    QRFx.Emit(world.petals, foot, to * 7f + Vector3.Cross(Vector3.up, to) * 4f, Random.Range(0.2f, 0.36f), 1f, new Color(0.4f, 0.6f, 0.3f, 0.9f));
                }
                world.Pull(core, shutting ? 12f : Mathf.Lerp(5f, 12f, k), 22f, shutting ? 60f : 34f);
                for (int i = 0; i < 5; i++)
                {
                    Vector3 o = Random.onUnitSphere * Random.Range(5f, 11f);
                    Vector3 v = -o.normalized * 9f + Vector3.Cross(Vector3.up, o).normalized * 5f;
                    QRFx.Emit(world.sparks, core + o, v, Random.Range(0.12f, 0.32f), 0.75f, Color.Lerp(c, Color.white, Random.value * 0.5f));
                }
                // purple lightning jumps into the hole
                if (t >= arcAt)
                {
                    arcAt = t + Random.Range(0.1f, 0.24f);
                    Vector3 from = core + Random.onUnitSphere * Random.Range(6f, 10f);
                    Bolt(from, core, 0.9f, 0.3f, new Color(0.85f, 0.7f, 1f, 1f), 0.12f, 9);
                }
                // slimes are dragged in
                for (int i = IsekaiEnemy.All.Count - 1; i >= 0; i--)
                {
                    if (i >= IsekaiEnemy.All.Count) continue;
                    IsekaiEnemy e = IsekaiEnemy.All[i];
                    if (e == null || e.kind != IsekaiEnemy.Kind.Slime) continue;
                    Vector3 to = core - e.transform.position;
                    float d = to.magnitude;
                    if (d > 16f) continue;
                    if (d < 1.6f) e.Hit(999f, Hole);
                    else e.Drag(to / d * (8f * dt));
                }
                if (!shutting && t >= tickAt)
                {
                    tickAt += 0.25f;
                    IsekaiEnemy.DamageArea(core + Vector3.down * 3f, 7f, 12f, Hole);
                    world.Scorch(g, Mathf.Lerp(1f, 5f, k));
                }
                game.Shake(shutting ? 0.03f + 0.2f * k : 0.03f, 0.1f);
                if (shutting && k >= 1f) break;
                yield return null;
            }

            // a moment in which there is nothing; then all it held is thrown out again, level, in a ring
            QRMagic.Draw(0f, core);
            QRMagic.SetHole(core, 0f);
            Destroy(holder);
            if (discM != null) Destroy(discM);
            if (lensM != null) Destroy(lensM);
            band.Close(0.1f);
            seal.growTo = 16f;
            seal.white = 1f;
            seal.Close(0.7f);
            if (tether != null) tether.End();
            yield return new WaitForSeconds(0.16f);

            QRFxAnim wave = QRFx.Ring(core, new Color(0.9f, 0.8f, 1f, 1f), 6f, 130f, 1.1f);
            wave.transform.rotation = level;
            QRFxAnim wave2 = QRFx.Ring(core, new Color(0.7f, 0.5f, 1f, 0.8f), 4f, 80f, 0.8f);
            wave2.transform.rotation = level;
            for (int i = 0; i < 170; i++)
            {
                float a = Random.value * Mathf.PI * 2f, sp = Random.Range(14f, 50f);
                Vector3 dir = level * new Vector3(Mathf.Cos(a), Random.Range(-0.1f, 0.1f), Mathf.Sin(a));
                QRFx.Emit(world.sparks, core, dir * sp, Random.Range(0.14f, 0.4f), Random.Range(0.7f, 1.7f), Color.Lerp(c, Color.white, Random.value * 0.7f));
            }
            for (int i = 0; i < 40; i++)
            {
                float a = Random.value * Mathf.PI * 2f, sp = Random.Range(8f, 24f);
                Vector3 dir = level * new Vector3(Mathf.Cos(a), Random.Range(0f, 0.25f), Mathf.Sin(a));
                QRFx.Emit(world.petals, core + Random.insideUnitSphere, dir * sp, Random.Range(0.2f, 0.4f), Random.Range(2f, 3.5f), new Color(0.45f, 0.7f, 0.3f, 0.9f));
            }
            for (int i = 0; i < 8; i++)
                Bolt(core, core + level * (Quaternion.Euler(0f, i * 45f + Random.Range(-15f, 15f), 0f) * Vector3.forward) * Random.Range(9f, 16f), 1.3f, 0.4f, new Color(0.88f, 0.72f, 1f, 1f), 0.28f, 10);
            Scar(g, 16f, new Color(0.75f, 0.45f, 1f, 1f), 4.5f);
            QRFx.Burst(world.motes, core, 90, 2f, 6f, 2f, 0.1f, 0.3f, 1.5f, 3.2f, c, Color.white);
            game.Glare(new Color(0.9f, 0.8f, 1f), 0.85f);
            QRFx.Flash(core, c, 12f, 60f, 0.7f);
            QRFx.Ring(g + Vector3.up * 0.1f, c, 2f, 45f, 0.8f);
            world.Blast(core, 14f, 12f);
            IsekaiEnemy.DamageArea(core + Vector3.down * 3f, 9f, 60f, Hole);
            game.Shake(0.26f, 0.9f);

            yield return new WaitForSeconds(1f);
            game.ClearMood();
        }

        // ------------------------------------------------------------------ 7 TORNADO
        // How it comes: a circle of runes is written on the ground, rings of runes are written in the air one above another,
        // a lid of cloud winds itself up. Then lightning comes down through the rings, everything is white for an instant,
        // and the funnel is driven down the path of it. From then on it walks forward and takes on what it passes over:
        // over fire it draws the fire up into itself and becomes a pillar of flame. At the end it draws back up into the cloud.
        IEnumerator TornadoRun(Vector3 target)
        {
            const float tall = 26f, footWide = 1.7f, topWide = 9.5f, gather = 1.15f, slam = 0.3f, leave = 1.5f, life = 10f;
            Vector3 pos = Ground(target);
            Vector3 dir = cam.forward;
            dir.y = 0f;
            dir = dir.sqrMagnitude > 0.01f ? dir.normalized : Vector3.forward;
            Vector3 side = Vector3.Cross(Vector3.up, dir);
            StaffSpark(Colors[Tornado]);

            var holder = new GameObject("Tornado");
            Material funnelM = null, lidM = null;
            GameObject lidG = null;
            if (QRMagic.Has(QRMagic.funnelBase))
            {
                GameObject fg = QRMagic.Piece("Funnel", QRMagic.Card, QRMagic.funnelBase, out funnelM);
                fg.transform.SetParent(holder.transform, false);
            }
            if (QRMagic.Has(QRMagic.lidBase))
            {
                lidG = QRMagic.Piece("Cloud", QRMagic.Quad, QRMagic.lidBase, out lidM);
                lidG.transform.SetParent(holder.transform, false);
                lidG.transform.localScale = new Vector3(96f, 1f, 96f);
            }
            var cyan = new Vector4(0.6f, 1.5f, 1.7f, 1f);
            QRSigil seal = QRMagic.Sigil(pos + Vector3.up * 0.2f, 6.5f, cyan, Corners[Tornado], 0.6f, 0.5f, 0f);
            float[] ringAt = { 0.2f, 0.45f, 0.72f };
            float[] ringWide = { 4.5f, 6.5f, 9f };
            var rings = new QRSigil[3];
            for (int i = 0; i < 3; i++)
                rings[i] = QRMagic.Sigil(pos + Vector3.up * (tall * ringAt[i]), ringWide[i], cyan, Corners[Tornado], (i % 2 == 1 ? -1f : 1f) * (0.9f + 0.3f * i), 0.35f + 0.25f * i, 0f);
            game.SetMood(new Color(0.55f, 0.6f, 0.62f), 0.5f);
            // its own light, so the funnel glows from inside
            var glow = new GameObject("Light").AddComponent<Light>();
            glow.transform.SetParent(holder.transform, false);
            glow.type = LightType.Point;
            glow.range = 22f;
            glow.intensity = 0f;
            glow.shadows = LightShadows.None;

            bool struck = false, burning = false;
            float t = 0f, tickAt = 0f, boltAt = gather + 0.8f, dustAt = 0f;
            float grown = 0f, down = 0f, fire = 0f, cloud = 0f, flash = 0f;
            Vector3 lean = Vector3.zero;
            while (t < life + leave)
            {
                float dt = Time.deltaTime;
                t += dt;
                bool leaving = t > life;
                grown = Mathf.MoveTowards(grown, 1f, dt / gather);
                cloud = Mathf.MoveTowards(cloud, t > life + leave - 0.9f ? 0f : 1f, dt / 0.9f);
                if (!struck && t >= gather)
                {
                    // lightning comes down through the rings into the circle: they flare white, burst and are gone
                    struck = true;
                    flash = 1f;
                    QRMagic.Strike(pos, tall, new Vector4(2.4f, 2.8f, 4f, 1f), 0.5f);
                    for (int i = 0; i < 3; i++)
                    {
                        rings[i].white = 1f;
                        rings[i].power = 1.8f;
                        rings[i].growTo = ringWide[i] * 1.6f;
                        rings[i].Close(0.35f);
                    }
                    game.Glare(new Color(0.9f, 0.95f, 1f), 0.6f);
                    QRFx.Flash(pos + Vector3.up * 3f, new Color(0.8f, 0.9f, 1f), 9f, 50f, 0.35f);
                    QRFx.Ring(pos + Vector3.up * 0.1f, new Color(0.85f, 0.95f, 1f, 1f), 2f, 30f, 0.6f);
                    QRFx.Burst(world.sparks, pos + Vector3.up * 0.3f, 50, 0.5f, 12f, 8f, 0.1f, 0.3f, 0.4f, 1f, new Color(0.8f, 0.95f, 1f), Color.white);
                    game.Shake(0.14f, 0.4f);
                }
                if (struck) down = Mathf.MoveTowards(down, leaving ? 0f : 1f, dt / (leaving ? leave : slam));
                flash = Mathf.MoveTowards(flash, 0f, dt * 2.5f);
                bool stands = down > 0.9f && !leaving;
                if (stands) pos += dir * (3.4f * dt) + side * (Mathf.Sin(t * 0.9f) * 1.6f * dt);
                if (!burning && stands && world.IsBurning(pos))
                {
                    burning = true;
                    game.Toast("FIRE TORNADO!", Colors[Fire]);
                }
                fire = Mathf.MoveTowards(fire, burning ? 1f : 0f, dt * 0.7f);
                // it leans back from the way it goes
                lean = Vector3.Lerp(lean, stands ? -dir * 5f : Vector3.zero, Mathf.Min(1f, dt * 1.5f));

                if (funnelM != null)
                {
                    funnelM.SetVector("_Base", new Vector4(pos.x, 0f, pos.z, 1f));
                    funnelM.SetVector("_Shape", new Vector4(tall, footWide, topWide, down));
                    funnelM.SetVector("_Lean", new Vector4(lean.x, lean.z, fire, 0f));
                }
                if (lidG != null)
                {
                    lidG.transform.position = pos + lean + Vector3.up * (tall + 0.6f);
                    lidM.SetVector("_Lid", new Vector4(cloud, fire, flash, grown));
                }
                seal.transform.position = pos + Vector3.up * 0.2f;
                seal.power = leaving ? down : 0.85f;
                seal.tint = Vector4.Lerp(cyan, new Vector4(5f, 1.4f, 0.3f, 1f), fire);
                QRMagic.SetTwist(pos, 7f, stands ? 1f : 0f);
                glow.transform.position = pos + Vector3.up * 5f;
                glow.color = Color.Lerp(new Color(0.75f, 0.9f, 1f), new Color(1f, 0.55f, 0.2f), fire);
                glow.intensity = Mathf.Lerp(2.6f, 6f, fire) * down;

                // while it gathers: the grass begins to go round, dust and leaves wind up out of the circle in a small whirl
                if (!stands)
                {
                    float a0 = Random.value * Mathf.PI * 2f;
                    var rim = new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0));
                    QRFx.Emit(world.petals, pos + rim * Random.Range(0.5f, 3f) + Vector3.up * 0.3f, Vector3.Cross(Vector3.up, rim) * 6f + Vector3.up * Random.Range(2f, 6f) * grown,
                        Random.Range(0.2f, 0.36f), 1f, new Color(0.45f, 0.7f, 0.3f, 0.9f));
                }
                else
                {
                    // lightning inside the funnel lights the cloud
                    if (t >= boltAt)
                    {
                        boltAt = t + Random.Range(0.3f, 0.7f);
                        float h0 = Random.Range(0.5f, 4f), h1 = Random.Range(10f, tall - 2f);
                        Vector3 low = pos + Vector3.up * h0 + Random.insideUnitSphere * 0.6f;
                        Vector3 top2 = pos + lean * Mathf.Pow(h1 / tall, 1.6f) + Vector3.up * h1 + Random.insideUnitSphere * 1.5f;
                        Color bc = burning ? new Color(1f, 0.8f, 0.4f, 1f) : new Color(0.8f, 0.95f, 1f, 1f);
                        Bolt(low, top2, 1.1f, 0.4f, bc, 0.12f, 11);
                        Bolt(low, top2, 1.1f, 1.2f, new Color(bc.r, bc.g, bc.b, 0.35f), 0.12f, 11);
                        QRFx.Flash(Vector3.Lerp(low, top2, 0.5f), bc, 4f, 20f, 0.16f);
                        flash = Mathf.Max(flash, 0.7f);
                    }
                    // rings of dust run out from its foot
                    if (t >= dustAt)
                    {
                        dustAt = t + 0.45f;
                        QRFx.Ring(pos + Vector3.up * 0.08f, burning ? new Color(1f, 0.55f, 0.2f, 0.6f) : new Color(0.8f, 0.85f, 0.8f, 0.55f), 2f, 10f, 0.55f);
                    }
                    world.Whirl(pos, 7f, 30f);
                    // what it has picked up goes round it and up: dust, leaves, sparks when it burns
                    for (int i = 0; i < 2; i++)
                    {
                        float a0 = Random.value * Mathf.PI * 2f;
                        var rim = new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0));
                        Vector3 around = Vector3.Cross(Vector3.up, rim);
                        QRFx.Emit(world.sparks, pos + rim * Random.Range(0.6f, 2.6f) + Vector3.up * Random.Range(0.2f, 9f), around * 10f + Vector3.up * 5f,
                            Random.Range(0.08f, 0.2f), 0.9f, burning ? new Color(1f, 0.6f, 0.2f, 1f) : new Color(0.6f, 0.56f, 0.48f, 0.8f));
                        QRFx.Emit(world.petals, pos + rim * Random.Range(1f, 4.5f) + Vector3.up * Random.Range(0.3f, 12f), around * 9f + Vector3.up * 4f - rim * 2f,
                            Random.Range(0.2f, 0.4f), 1.2f, burning ? new Color(0.25f, 0.2f, 0.18f, 0.9f) : new Color(0.45f, 0.7f, 0.3f, 0.9f));
                    }
                    // slimes are picked up and thrown around
                    for (int i = IsekaiEnemy.All.Count - 1; i >= 0; i--)
                    {
                        if (i >= IsekaiEnemy.All.Count) continue;
                        IsekaiEnemy e = IsekaiEnemy.All[i];
                        if (e == null || e.kind != IsekaiEnemy.Kind.Slime) continue;
                        Vector3 to = pos - e.transform.position;
                        to.y = 0f;
                        float d = to.magnitude;
                        if (d > 5f || d < 0.01f) continue;
                        Vector3 inward = to / d;
                        e.Drag((Vector3.Cross(Vector3.up, inward) * 6f + inward * 2f + Vector3.up * 14f) * dt);
                    }
                    if (t >= tickAt)
                    {
                        tickAt = t + 0.25f;
                        IsekaiEnemy.DamageArea(pos, 3.5f, burning ? 22f : 10f, burning ? Fire : Tornado);
                        if (burning) world.Ignite(pos, 3f, 0.5f);
                    }
                    Vector3 pp = game.PlayerPos - pos;
                    pp.y = 0f;
                    if (pp.magnitude < 16f) game.Shake(0.03f, 0.1f);
                }
                if (leaving && t - dt <= life) game.ClearMood();
                yield return null;
            }
            QRMagic.SetTwist(pos, 7f, 0f);
            seal.Close(0.5f);
            for (int i = 0; i < 3; i++)
                if (rings[i] != null) rings[i].Close(0.2f);
            Destroy(holder);
            if (funnelM != null) Destroy(funnelM);
            if (lidM != null) Destroy(lidM);
            game.ClearMood();
        }
    }
}
