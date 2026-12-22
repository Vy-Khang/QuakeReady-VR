using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace QuakeReady
{
    // Act 3 enemies, all built from simple shapes in code:
    //   Slime  - hops after the player; every spell works on it (Growth calms it down)
    //   Shard  - a Quake Shard; only the right element breaks it
    //   Titan  - the Quake Titan: stomps (jump over the shockwave) and throws boulders
    public class IsekaiEnemy : MonoBehaviour
    {
        public enum Kind { Slime, Shard, Titan }
        public static readonly List<IsekaiEnemy> All = new List<IsekaiEnemy>();

        public Kind kind;
        public float hp = 30f, maxHp = 30f;
        public int need = -1;              // shards: the element that breaks them
        public float radius = 0.7f, tall = 1f;
        public bool dead, friendly;

        float frozenT, burnT, slowT, stunT, hopT, attackT, hintT, walk, size = 1f;
        int tint;                          // 0 normal, 1 frozen, 2 burning
        Transform body, legL, legR, armL, armR;
        Material bodyMat;
        Color baseColor;
        bool attacking;
        GameObject rock;
        readonly List<Transform> parts = new List<Transform>();
        readonly List<GameObject> glowParts = new List<GameObject>();

        static readonly Color Ice = new Color(0.75f, 0.92f, 1f);
        static readonly Color Hot = new Color(1f, 0.5f, 0.15f);

        void OnEnable() { All.Add(this); }
        void OnDisable() { All.Remove(this); }
        void OnDestroy() { if (bodyMat != null) Destroy(bodyMat); }

        // ================================================================== making them
        public static IsekaiEnemy SpawnSlime(Vector3 pos, Color color, float size)
        {
            var root = new GameObject("Slime");
            root.transform.position = pos;
            var e = root.AddComponent<IsekaiEnemy>();
            e.kind = Kind.Slime;
            e.size = size;
            e.hp = e.maxHp = 30f * size;
            e.radius = 0.6f * size;
            e.tall = 1f * size;
            e.baseColor = color;
            e.bodyMat = QRFx.LitNew(color, 0.7f);
            e.body = QRFx.Prim(PrimitiveType.Sphere, "Body", root.transform, new Vector3(0f, 0.45f * size, 0f), Vector3.one * size, e.bodyMat).transform;
            Material eye = QRFx.Unlit(new Color(0.05f, 0.05f, 0.08f));
            QRFx.Prim(PrimitiveType.Sphere, "Eye_L", e.body, new Vector3(-0.18f, 0.12f, 0.42f), Vector3.one * 0.12f, eye);
            QRFx.Prim(PrimitiveType.Sphere, "Eye_R", e.body, new Vector3(0.18f, 0.12f, 0.42f), Vector3.one * 0.12f, eye);
            e.hopT = Random.value * 6f;
            return e;
        }

        public static IsekaiEnemy SpawnShard(Vector3 pos, int need, Color color, string label)
        {
            var root = new GameObject("Quake_Shard");
            root.transform.position = pos;
            var e = root.AddComponent<IsekaiEnemy>();
            e.kind = Kind.Shard;
            e.need = need;
            e.hp = e.maxHp = 3f;
            e.radius = 1.6f;
            e.tall = 4f;
            e.baseColor = color;
            e.bodyMat = new Material(QRFx.Unlit(color));
            e.body = new GameObject("Crystals").transform;
            e.body.SetParent(root.transform, false);
            GameObject c1 = QRFx.Box("Crystal", e.body, new Vector3(0f, 1.9f, 0f), new Vector3(1f, 3.6f, 1f), e.bodyMat, true);
            c1.transform.localRotation = Quaternion.Euler(8f, 45f, 6f);
            GameObject c2 = QRFx.Box("Crystal", e.body, new Vector3(0.8f, 1.1f, 0.3f), new Vector3(0.7f, 2.3f, 0.7f), e.bodyMat, true);
            c2.transform.localRotation = Quaternion.Euler(-14f, 20f, -22f);
            GameObject c3 = QRFx.Box("Crystal", e.body, new Vector3(-0.7f, 0.9f, -0.4f), new Vector3(0.6f, 1.9f, 0.6f), e.bodyMat, true);
            c3.transform.localRotation = Quaternion.Euler(12f, 70f, 24f);
            var l = root.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = color;
            l.range = 12f;
            l.intensity = 3f;
            // a beam of light so the shard can be found from far away
            LineRenderer beam = QRFx.Line("Beam", root.transform, QRFx.Additive(QRFx.BeamTex, new Color(color.r, color.g, color.b, 0.5f)), 0.8f, 2);
            beam.SetPosition(0, pos + Vector3.up * 3.5f);
            beam.SetPosition(1, pos + Vector3.up * 70f);
            var text = new GameObject("Label");
            text.transform.SetParent(root.transform, false);
            text.transform.localPosition = new Vector3(0f, 5f, 0f);
            var tm = text.AddComponent<TextMesh>();
            tm.text = label;
            tm.font = QRUi.Font;
            tm.fontSize = 48;
            tm.characterSize = 0.09f;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.fontStyle = FontStyle.Bold;
            tm.color = Color.white;
            text.GetComponent<MeshRenderer>().sharedMaterial = QRUi.Font.material;
            text.AddComponent<QRBillboard>();
            return e;
        }

        public static IsekaiEnemy SpawnTitan(Vector3 pos)
        {
            var root = new GameObject("Quake_Titan");
            root.transform.position = pos;
            var e = root.AddComponent<IsekaiEnemy>();
            e.kind = Kind.Titan;
            e.hp = e.maxHp = 700f;
            e.radius = 2.4f;
            e.tall = 6.5f;
            e.attackT = 4f;
            var rb = root.AddComponent<Rigidbody>();
            rb.isKinematic = true;
            Material stone = QRFx.Lit(new Color(0.42f, 0.4f, 0.42f));
            Material dark = QRFx.Lit(new Color(0.3f, 0.29f, 0.32f));
            Material glow = QRFx.Unlit(new Color(1f, 0.55f, 0.15f));
            Transform t = root.transform;
            e.legL = Pivot(t, "Leg_L", new Vector3(-0.85f, 2.5f, 0f));
            e.legR = Pivot(t, "Leg_R", new Vector3(0.85f, 2.5f, 0f));
            e.armL = Pivot(t, "Arm_L", new Vector3(-2.1f, 4.9f, 0f));
            e.armR = Pivot(t, "Arm_R", new Vector3(2.1f, 4.9f, 0f));
            e.Part(e.legL, new Vector3(0f, -1.25f, 0f), new Vector3(1.2f, 2.5f, 1.3f), dark);
            e.Part(e.legR, new Vector3(0f, -1.25f, 0f), new Vector3(1.2f, 2.5f, 1.3f), dark);
            e.Part(t, new Vector3(0f, 3.8f, 0f), new Vector3(3.1f, 2.7f, 1.9f), stone);
            e.Part(t, new Vector3(0f, 5.8f, 0f), new Vector3(1.4f, 1.3f, 1.4f), stone);
            e.Part(e.armL, new Vector3(0f, -1.4f, 0f), new Vector3(0.95f, 2.8f, 0.95f), dark);
            e.Part(e.armR, new Vector3(0f, -1.4f, 0f), new Vector3(0.95f, 2.8f, 0.95f), dark);
            e.Part(e.armL, new Vector3(0f, -3.1f, 0f), new Vector3(1.3f, 1.1f, 1.3f), stone);
            e.Part(e.armR, new Vector3(0f, -3.1f, 0f), new Vector3(1.3f, 1.1f, 1.3f), stone);
            e.glowParts.Add(QRFx.Box("Core", t, new Vector3(0f, 3.9f, 0.97f), new Vector3(1.1f, 1.1f, 0.1f), glow));
            e.glowParts.Add(QRFx.Box("Eye_L", t, new Vector3(-0.34f, 5.9f, 0.71f), new Vector3(0.32f, 0.18f, 0.06f), glow));
            e.glowParts.Add(QRFx.Box("Eye_R", t, new Vector3(0.34f, 5.9f, 0.71f), new Vector3(0.32f, 0.18f, 0.06f), glow));
            return e;
        }

        static Transform Pivot(Transform parent, string name, Vector3 pos)
        {
            var g = new GameObject(name);
            g.transform.SetParent(parent, false);
            g.transform.localPosition = pos;
            return g.transform;
        }

        void Part(Transform parent, Vector3 pos, Vector3 scale, Material mat)
        {
            parts.Add(QRFx.Box("Rock", parent, pos, scale, mat, true).transform);
        }

        // ================================================================== taking hits
        // every enemy within r of the point is hit
        public static void DamageArea(Vector3 pos, float r, float dmg, int element)
        {
            for (int i = All.Count - 1; i >= 0; i--)
            {
                if (i >= All.Count) continue;
                IsekaiEnemy e = All[i];
                if (e == null || e.dead || e.friendly) continue;
                Vector3 d = pos - e.transform.position;
                d.y = d.y < 0f ? -d.y : Mathf.Max(0f, d.y - e.tall);
                float reach = r + e.radius;
                if (d.sqrMagnitude <= reach * reach) e.Hit(dmg, element);
            }
        }

        // is a slime close to this point? (the fire bolt stops on it)
        public static bool SlimeNear(Vector3 pos, float r)
        {
            for (int i = 0; i < All.Count; i++)
            {
                IsekaiEnemy e = All[i];
                if (e == null || e.dead || e.friendly || e.kind != Kind.Slime) continue;
                Vector3 c = e.transform.position + Vector3.up * (0.5f * e.size);
                if ((c - pos).sqrMagnitude <= (r + e.radius) * (r + e.radius)) return true;
            }
            return false;
        }

        // pull or throw a slime (black hole, tornado)
        public void Drag(Vector3 delta)
        {
            if (kind != Kind.Slime || dead) return;
            Vector3 p = transform.position + delta;
            if (p.y < 0f) p.y = 0f;
            transform.position = p;
        }

        public void Hit(float dmg, int element)
        {
            if (dead || friendly) return;
            IsekaiGame game = IsekaiGame.Instance;
            IsekaiWorld world = IsekaiWorld.Instance;
            Vector3 mid = transform.position + Vector3.up * (tall * 0.5f);
            switch (kind)
            {
                case Kind.Slime:
                    if (element == IsekaiSpells.Growth) { Calm(); return; }
                    if (element == IsekaiSpells.Frost) frozenT = 4f;
                    if (element == IsekaiSpells.Fire) burnT = 3f;
                    hp -= dmg;
                    if (world != null) QRFx.Burst(world.sparks, mid, 6, 0.2f, 4f, 2f, 0.15f, 0.3f, 0.3f, 0.6f, baseColor, Color.white);
                    if (hp <= 0f) Die();
                    break;

                case Kind.Shard:
                    bool right = element == need || (need == IsekaiSpells.Fire && element == IsekaiSpells.Boom);
                    if (!right)
                    {
                        if (game != null && Time.time > hintT)
                        {
                            hintT = Time.time + 2.5f;
                            game.Toast("The shard resists that. It needs " + IsekaiSpells.Names[need] + "!", new Color(1f, 0.85f, 0.4f));
                        }
                        return;
                    }
                    hp -= element == IsekaiSpells.Boom ? 3f : 1f;
                    QRFx.Ring(transform.position + Vector3.up * 0.1f, baseColor, 2f, 9f, 0.5f);
                    if (world != null) QRFx.Burst(world.sparks, mid, 20, 0.5f, 7f, 3f, 0.2f, 0.45f, 0.4f, 0.9f, baseColor, Color.white);
                    if (hp <= 0f) Die();
                    else if (game != null) game.Toast("The shard cracks!  " + Mathf.CeilToInt(hp) + " more hit" + (hp > 1.5f ? "s" : ""), new Color(0.6f, 0.9f, 1f));
                    break;

                case Kind.Titan:
                    if (element == IsekaiSpells.Growth)
                    {
                        stunT = 2.5f;
                        if (game != null && Time.time > hintT)
                        {
                            hintT = Time.time + 3f;
                            game.Toast("Roots hold the Titan in place!", new Color(0.5f, 1f, 0.6f));
                        }
                        return;
                    }
                    if (element == IsekaiSpells.Frost) slowT = 5f;
                    if (element == IsekaiSpells.Fire) burnT = 3f;
                    hp -= dmg;
                    if (hp <= 0f) Die();
                    break;
            }
        }

        void Calm()
        {
            friendly = true;
            All.Remove(this);
            QRFx.Prim(PrimitiveType.Sphere, "Flower", body, new Vector3(0f, 0.52f, 0f), Vector3.one * 0.3f, QRFx.Unlit(new Color(1f, 0.6f, 0.85f)));
            QRFx.Prim(PrimitiveType.Sphere, "Flower_Centre", body, new Vector3(0f, 0.62f, 0f), Vector3.one * 0.14f, QRFx.Unlit(new Color(1f, 0.95f, 0.4f)));
            IsekaiWorld world = IsekaiWorld.Instance;
            if (world != null) QRFx.Burst(world.petals, transform.position + Vector3.up, 16, 0.4f, 2.5f, 2f, 0.2f, 0.4f, 1f, 2f, new Color(1f, 0.6f, 0.85f), Color.white);
            IsekaiGame game = IsekaiGame.Instance;
            if (game != null)
            {
                game.Toast("The slime is calm now. It likes the flowers.", new Color(0.5f, 1f, 0.6f));
                game.OnEnemyDown(this);
            }
        }

        void Die()
        {
            if (dead) return;
            dead = true;
            All.Remove(this);
            StopAllCoroutines();
            IsekaiWorld world = IsekaiWorld.Instance;
            IsekaiGame game = IsekaiGame.Instance;
            Vector3 pos = transform.position;
            Vector3 mid = pos + Vector3.up * (tall * 0.5f);
            if (rock != null) Destroy(rock);

            if (kind == Kind.Slime)
            {
                if (world != null) QRFx.Burst(world.sparks, mid, 24, 0.3f, 6f, 4f, 0.2f, 0.5f, 0.4f, 0.9f, baseColor, Color.white);
                QRFx.Ring(pos + Vector3.up * 0.05f, baseColor, 0.5f, 3.5f, 0.35f);
                var a = gameObject.AddComponent<QRFxAnim>();
                a.life = 0.25f;
                a.useScale = true;
                a.scaleFrom = transform.localScale;
                a.scaleTo = Vector3.one * 0.05f;
            }
            else if (kind == Kind.Shard)
            {
                QRFx.Ring(pos + Vector3.up * 0.1f, baseColor, 2f, 30f, 0.9f);
                QRFx.Flash(mid, baseColor, 10f, 30f, 0.6f);
                if (world != null)
                {
                    QRFx.Burst(world.sparks, mid, 70, 1f, 12f, 6f, 0.25f, 0.6f, 0.6f, 1.4f, baseColor, Color.white);
                    world.Debris(mid, 12, QRFx.Unlit(baseColor), 0.5f, 6f);
                }
                if (game != null) game.Shake(0.15f, 0.6f);
                Destroy(gameObject);
            }
            else
            {
                // the Titan falls apart into loose rocks
                foreach (GameObject g in glowParts) if (g != null) Destroy(g);
                foreach (Transform part in parts)
                {
                    if (part == null) continue;
                    part.SetParent(null, true);
                    var rb = part.gameObject.AddComponent<Rigidbody>();
                    rb.mass = 200f;
                    rb.AddExplosionForce(9f, mid + Vector3.down, 12f, 0.4f, ForceMode.VelocityChange);
                    if (world != null) world.AddBody(rb);
                }
                QRFx.Ring(pos + Vector3.up * 0.1f, new Color(1f, 0.7f, 0.3f), 3f, 50f, 1.2f);
                QRFx.Flash(mid, new Color(1f, 0.7f, 0.4f), 14f, 50f, 0.9f);
                if (world != null)
                {
                    QRFx.Burst(world.flames, mid, 60, 1.5f, 10f, 5f, 2f, 5f, 0.6f, 1.3f, new Color(1f, 0.5f, 0.15f), new Color(1f, 0.9f, 0.4f));
                    QRFx.Burst(world.smoke, mid, 30, 2f, 6f, 3f, 3f, 6f, 1.5f, 3f, new Color(0.25f, 0.24f, 0.25f, 0.6f), new Color(0.4f, 0.4f, 0.4f, 0.5f));
                }
                if (game != null) game.Shake(0.35f, 1.5f);
                Destroy(gameObject);
            }
            if (game != null) game.OnEnemyDown(this);
        }

        // ================================================================== every frame
        void Update()
        {
            if (dead) return;
            float dt = Time.deltaTime;
            if (kind == Kind.Slime) UpdateSlime(dt);
            else if (kind == Kind.Shard) body.Rotate(0f, dt * 25f, 0f);
            else UpdateTitan(dt);
        }

        void SetTint(int which)
        {
            if (tint == which || bodyMat == null) return;
            tint = which;
            QRFx.SetColor(bodyMat, which == 1 ? Ice : (which == 2 ? Color.Lerp(baseColor, Hot, 0.6f) : baseColor));
        }

        void UpdateSlime(float dt)
        {
            IsekaiWorld world = IsekaiWorld.Instance;
            IsekaiGame game = IsekaiGame.Instance;
            Vector3 pos = transform.position;
            // falling back to the ground after a tornado or a black hole
            if (pos.y > 0f) { pos.y = Mathf.Max(0f, pos.y - 9f * dt); transform.position = pos; }

            if (!friendly && world != null)
            {
                if (burnT > 0f)
                {
                    burnT -= dt;
                    hp -= 10f * dt;
                    if (Random.value < dt * 10f)
                        QRFx.Emit(world.flames, pos + Vector3.up * 0.6f, new Vector3(0f, 2f, 0f), Random.Range(0.5f, 1f), 0.5f, Hot);
                    if (hp <= 0f) { Die(); return; }
                }
                else if (world.IsBurning(pos)) burnT = 1f;
            }
            if (frozenT > 0f)
            {
                frozenT -= dt;
                SetTint(1);
                return;
            }
            SetTint(burnT > 0f ? 2 : 0);

            hopT += dt * (friendly ? 2.5f : 4.5f);
            float hop = Mathf.Abs(Mathf.Sin(hopT));
            body.localPosition = new Vector3(0f, (0.42f + hop * 0.45f) * size, 0f);
            body.localScale = new Vector3(1.15f - hop * 0.2f, 0.8f + hop * 0.3f, 1.15f - hop * 0.2f) * size;
            if (friendly || game == null) return;

            Vector3 to = game.PlayerPos - pos;
            float dy = Mathf.Abs(to.y);
            to.y = 0f;
            float d = to.magnitude;
            if (d > 0.9f && d < 60f)
            {
                pos += to / d * (2.4f * (0.4f + hop) * dt);
                if (world != null) pos = world.Clamp(pos);
                transform.position = pos;
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(to / d), 6f * dt);
            }
            if (d < 0.55f + radius && dy < 1.7f && Time.time > attackT)
            {
                attackT = Time.time + 1.4f;
                game.HurtPlayer(1, "A slime hit you! Keep your distance.");
            }
        }

        void UpdateTitan(float dt)
        {
            IsekaiWorld world = IsekaiWorld.Instance;
            IsekaiGame game = IsekaiGame.Instance;
            if (game == null) return;
            Vector3 pos = transform.position;
            if (burnT > 0f)
            {
                burnT -= dt;
                hp -= 8f * dt;
                if (world != null && Random.value < dt * 16f)
                    QRFx.Emit(world.flames, pos + new Vector3(Random.Range(-1.5f, 1.5f), Random.Range(2f, 6f), Random.Range(-1f, 1f)), new Vector3(0f, 2.5f, 0f), Random.Range(1f, 2f), 0.6f, Hot);
                if (hp <= 0f) { Die(); return; }
            }
            if (slowT > 0f) slowT -= dt;
            if (stunT > 0f) { stunT -= dt; return; }
            if (attacking) return;

            Vector3 to = game.PlayerPos - pos;
            to.y = 0f;
            float d = to.magnitude;
            float speed = slowT > 0f ? 0.8f : 1.8f;
            if (d > 0.1f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(to / d), 2f * dt);
            if (d > 5.5f)
            {
                pos += to / d * (speed * dt);
                if (world != null) pos = world.Clamp(pos);
                transform.position = pos;
                walk += dt * speed * 2.2f;
            }
            float sw = Mathf.Sin(walk) * 24f;
            legL.localRotation = Quaternion.Euler(sw, 0f, 0f);
            legR.localRotation = Quaternion.Euler(-sw, 0f, 0f);
            armL.localRotation = Quaternion.Euler(-sw * 0.7f, 0f, 0f);
            armR.localRotation = Quaternion.Euler(sw * 0.7f, 0f, 0f);

            attackT -= dt;
            if (attackT <= 0f)
            {
                attackT = slowT > 0f ? 7f : 5.5f;
                StartCoroutine(d < 13f ? Stomp() : Boulder());
            }
        }

        // lifts a foot, slams it down: a shockwave runs along the ground. Jumping avoids it.
        IEnumerator Stomp()
        {
            attacking = true;
            IsekaiGame game = IsekaiGame.Instance;
            IsekaiWorld world = IsekaiWorld.Instance;
            Vector3 p = transform.position;
            if (game != null) game.Toast("The Titan lifts its foot.  JUMP (Space) when it lands!", new Color(1f, 0.85f, 0.4f));
            QRFxAnim mark = QRFx.Ring(p + Vector3.up * 0.08f, new Color(1f, 0.2f, 0.1f, 0.9f), 2f, 24f, 1.25f);
            mark.easeOut = false;
            float t = 0f;
            while (t < 1.25f)
            {
                t += Time.deltaTime;
                legR.localRotation = Quaternion.Euler(-55f * Mathf.Clamp01(t / 0.9f), 0f, 0f);
                yield return null;
            }
            legR.localRotation = Quaternion.identity;
            QRFx.Ring(p + Vector3.up * 0.1f, new Color(1f, 0.7f, 0.3f, 1f), 3f, 28f, 0.6f);
            if (world != null)
            {
                QRFx.Burst(world.smoke, p, 24, 2.5f, 7f, 2f, 1.5f, 3f, 1f, 2f, new Color(0.5f, 0.45f, 0.4f, 0.5f), new Color(0.7f, 0.65f, 0.6f, 0.4f));
                world.Blast(p, 10f, 5f);
            }
            if (game != null)
            {
                game.Shake(0.25f, 0.8f);
                Vector3 pp = game.PlayerPos;
                float dist = Mathf.Sqrt((pp.x - p.x) * (pp.x - p.x) + (pp.z - p.z) * (pp.z - p.z));
                if (dist < 12f && game.PlayerGrounded) game.HurtPlayer(1, "The shockwave hit you! Jump over it next time.");
            }
            yield return new WaitForSeconds(0.9f);
            attacking = false;
        }

        // throws a rock at the place where the player is standing now
        IEnumerator Boulder()
        {
            attacking = true;
            IsekaiGame game = IsekaiGame.Instance;
            IsekaiWorld world = IsekaiWorld.Instance;
            Vector3 target = game != null ? game.PlayerPos : transform.position + transform.forward * 10f;
            target.y = 0.06f;
            QRFxAnim mark = QRFx.Ring(target, new Color(1f, 0.2f, 0.1f, 0.9f), 6f, 6.4f, 1.7f);
            mark.easeOut = false;
            float t = 0f;
            while (t < 0.5f)
            {
                t += Time.deltaTime;
                armR.localRotation = Quaternion.Euler(-150f * Mathf.Clamp01(t / 0.5f), 0f, 0f);
                yield return null;
            }
            Vector3 start = transform.position + transform.right * 2.1f + Vector3.up * 7.5f;
            rock = QRFx.Prim(PrimitiveType.Sphere, "Boulder", null, start, Vector3.one * 1.5f, QRFx.Lit(new Color(0.4f, 0.38f, 0.4f)));
            t = 0f;
            while (t < 1.1f)
            {
                t += Time.deltaTime;
                float k = Mathf.Clamp01(t / 1.1f);
                Vector3 p = Vector3.Lerp(start, target, k);
                p.y += Mathf.Sin(k * Mathf.PI) * 6f;
                rock.transform.position = p;
                rock.transform.Rotate(300f * Time.deltaTime, 200f * Time.deltaTime, 0f);
                armR.localRotation = Quaternion.Euler(-150f * (1f - k), 0f, 0f);
                yield return null;
            }
            Destroy(rock);
            rock = null;
            QRFx.Ring(target, new Color(1f, 0.7f, 0.3f, 1f), 1f, 9f, 0.45f);
            if (world != null)
            {
                QRFx.Burst(world.smoke, target, 14, 1f, 5f, 3f, 1.2f, 2.4f, 0.8f, 1.6f, new Color(0.5f, 0.45f, 0.4f, 0.5f), new Color(0.7f, 0.65f, 0.6f, 0.4f));
                world.Blast(target, 4.5f, 6f);
                world.Scorch(target, 1.6f);
            }
            if (game != null)
            {
                game.Shake(0.12f, 0.4f);
                Vector3 pp = game.PlayerPos;
                pp.y = target.y;
                if ((pp - target).magnitude < 3.3f) game.HurtPlayer(1, "A boulder hit you! Keep moving.");
            }
            yield return new WaitForSeconds(0.6f);
            attacking = false;
        }
    }
}
