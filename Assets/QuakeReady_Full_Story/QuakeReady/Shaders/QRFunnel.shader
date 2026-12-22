// The funnel of the tornado, worked out through its whole depth along every line of sight (up to 72 steps) about an axis that bends:
// a soft body with no shell, thick at its heart, torn at its edge, with a thin sleeve of mist outside and dust round its foot.
// Over fire it draws the fire up into itself and becomes a pillar of flame painted in a few tones; over frost it whitens.
// The mesh is a card that only says which part of the view to work out; it stands between the eye and the funnel.
// The technique follows "Small Magic" by @blendi (MIT licence); see QRMagic.hlsl.
Shader "QuakeReady/Funnel"
{
    Properties
    {
        _Base ("Its foot (world), brightness", Vector) = (0, 0, 0, 1)
        _Shape ("Height, width at the foot, width at the top, how far down it has come 0-1", Vector) = (34, 2.1, 13, 1)
        _Lean ("Lean x, lean z, fire 0-1, frost 0-1", Vector) = (0, 0, 0, 0)
    }

    SubShader
    {
        Tags { "Queue" = "Transparent+8" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Blend One OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Base;
                float4 _Shape;
                float4 _Lean;
            CBUFFER_END

            #include "QRMagic.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 w : TEXCOORD0;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 mid = _Base.xyz + float3(_Lean.x * 0.5, 0.0, _Lean.y * 0.5);
                float2 toEye = _WorldSpaceCameraPos.xz - mid.xz + float2(1e-4, 0.0);
                float dist = length(toEye);
                float2 f = toEye / dist, r = float2(-f.y, f.x);
                float Rb = _Shape.z * 1.5 + length(_Lean.xy) * 0.5 + 4.0;
                float nearK = clamp(dist - 1.2, 0.0, Rb);
                float3 w = mid + float3(f.x, 0.0, f.y) * nearK + float3(r.x, 0.0, r.y) * v.positionOS.x * (Rb + 1.0) + float3(0.0, -4.5 + v.positionOS.y * (_Shape.x + 6.5), 0.0);
                o.w = w;
                o.positionCS = TransformWorldToHClip(w);
                return o;
            }

            float2 Axis(float h)
            {
                float now = _Time.y;
                return _Lean.xy * pow(h, 1.6) + float2(sin(h * 5.0 + now * 0.9), cos(h * 4.2 + now * 0.7)) * 1.4 * h * (1.0 - 0.3 * h);
            }

            half4 frag(Varyings i) : SV_Target
            {
                float now = _Time.y, Ht = _Shape.x;
                float3 ro = _WorldSpaceCameraPos.xyz, rd = normalize(i.w - ro);
                // where the line of sight is inside an upright drum that holds all of it
                float Rb = _Shape.z * 1.5 + length(_Lean.xy) * 0.5 + 4.0;
                float2 oc = ro.xz - _Base.xz - _Lean.xy * 0.5;
                float qa = dot(rd.xz, rd.xz), qb = dot(oc, rd.xz), qd = qb * qb - qa * (dot(oc, oc) - Rb * Rb);
                if (qd < 0.0 || qa < 1e-6) discard;
                qd = sqrt(qd);
                float t0 = max((-qb - qd) / qa, 0.0), t1 = (-qb + qd) / qa;
                if (abs(rd.y) > 1e-4)
                {
                    float ya = (_Base.y - 4.0 - ro.y) / rd.y, yb = (_Base.y + Ht - ro.y) / rd.y;
                    t0 = max(t0, min(ya, yb));
                    t1 = min(t1, max(ya, yb));
                }
                if (t1 <= t0) discard;
                // each line of sight starts a different part of a step in, or the steps show as rings
                float ign = frac(52.9829189 * frac(dot(i.positionCS.xy, float2(0.06711056, 0.00583715))));
                float across = max(length(rd.xz), 0.05), climb = 1.3 * abs(rd.y), t = t0, tip = 1.0 - _Shape.w, fireH = _Lean.z * 1.25, in0 = 0.0;
                float3 col = float3(0.0, 0.0, 0.0);
                float A = 0.0;
                float3 sun = normalize(_MainLightPosition.xyz);
                float3 day = _MainLightColor.rgb * 0.72 + float3(0.28, 0.315, 0.39);
                float stood = smoothstep(0.9, 1.0, _Shape.w), low = lerp(tip - 0.03, -4.0 / Ht, stood);
                [loop]
                for (int s = 0; s < 72; s++)
                {
                    if (t > t1) break;
                    float3 p = ro + rd * t;
                    float h = (p.y - _Base.y) / Ht;
                    if (h < low) { t += max(0.15, (low - h) * Ht / max(abs(rd.y), 0.05) * 0.9); continue; }
                    float taper = max(smoothstep(tip - 0.03, tip + 0.16, h), stood);
                    float R = (_Shape.y + (_Shape.z - _Shape.y) * pow(clamp(h, 0.0, 1.0), 1.8)) * (0.15 + 0.85 * taper);
                    // where it stands on the ground it throws up a skirt of what lies there
                    float sk = max(0.0, 1.0 - max(h, 0.0) / 0.13);
                    R += _Shape.y * 1.7 * sk * sk * stood;
                    float2 q = p.xz - _Base.xz - Axis(clamp(h, 0.0, 1.0));
                    float rr = length(q), Rout = R * 1.5;
                    if (rr > Rout) { t += max(0.1, (rr - Rout) / (across + climb) * 0.9); continue; }
                    float ds = clamp(R * 0.1, 0.14, 1.0);
                    if (in0 < 0.5) { in0 = 1.0; t += ds * ign; continue; }
                    // it goes round: what is in it is drawn out along the way it goes and upward
                    float ang = atan2(q.y, q.x) - now * 2.6 + p.y * 0.42 + rr * 0.35;
                    float2 cs = float2(cos(ang), sin(ang));
                    float wv = qrNoise3(float3(cs * 1.1 + 9.0, p.y * 0.11 - now * 0.45));
                    float n1 = qrNoise3(float3(cs * 1.6 + wv * 1.3, p.y * 0.085 - now * 0.65 + rr * 0.12));
                    float n2 = qrNoise3(float3(cs * 4.4 + 4.0 + wv * 2.0, p.y * 0.5 - now * 2.0));
                    float n = n1 * 0.6 + n2 * 0.4, edge = R * (0.8 + 0.5 * n);
                    // thick at its heart (a little hollow down the very middle), thinning to nothing across the outer half; outside that a sleeve of mist, in rags
                    float dens = (1.0 - smoothstep(edge * 0.62, edge, rr)) * (0.6 + 0.4 * smoothstep(0.0, R * 0.4, rr));
                    dens += 0.1 * (1.0 - smoothstep(R * 0.95, Rout, rr)) * smoothstep(0.42, 0.75, n2 * 0.6 + wv * 0.4);
                    // its foot is lost in what it raises
                    float up = p.y - _Base.y;
                    if (up < -0.4) break;
                    float low2 = 1.0 - smoothstep(0.4, 4.0 + 3.0 * wv, up);
                    dens += 0.34 * stood * low2 * (1.0 - smoothstep(R * 0.5, Rout, rr)) * smoothstep(0.3, 0.72, n2 * 0.55 + n1 * 0.45);
                    dens *= smoothstep(0.0, 1.1 + 3.4 * n1 + 1.6 * n2, up) * (0.4 + 0.6 * smoothstep(0.0, 5.0, up));
                    if (dens < 0.004) { t += ds; continue; }
                    float a = 1.0 - exp(-dens * ds * 7.0 / max(R * 0.34, 0.6));
                    // lit on the side the sun is, darker the deeper into it the eye has gone
                    float tone = dot(normalize(float3(q.x, -0.25 * rr, q.y)), sun) * 0.75 + (n - 0.5) * 1.1 + 0.02 - A * 0.3;
                    float3 c = lerp(float3(0.03, 0.045, 0.1), float3(0.13, 0.17, 0.27), smoothstep(-0.5, -0.12, tone));
                    c = lerp(c, float3(0.36, 0.42, 0.52), smoothstep(-0.1, 0.25, tone));
                    c = lerp(c, float3(0.9, 0.9, 0.86), smoothstep(0.3, 0.62, tone));
                    c *= day;
                    // dust at its foot; white where it has passed over frost
                    c = lerp(c, float3(0.78, 0.66, 0.5) * (0.7 + 0.5 * n), max((1.0 - smoothstep(0.0, 0.2, h)) * 0.6, (1.0 - smoothstep(0.5, 6.0, up)) * lerp(0.3, 0.85, smoothstep(R * 0.3, R * 0.85, rr))));
                    c = lerp(c, float3(0.84, 0.93, 1.0) * (0.7 + 0.45 * n), _Lean.w * 0.85);
                    // fire: drawn up into it from below, climbing as it takes more; above the fire it is smoke
                    float burn = _Lean.z * (1.0 - smoothstep(fireH - 0.3, fireH + 0.05, h + (n - 0.5) * 0.3));
                    c = lerp(c, c * float3(0.4, 0.34, 0.34), _Lean.z * 0.75);
                    float temp = clamp((1.0 - rr / max(edge, 0.01)) + (n - 0.5) * 1.4 + 0.3 - A * 0.25, 0.0, 1.2);
                    float3 fc = lerp(float3(0.45, 0.03, 0.01), float3(1.5, 0.2, 0.03), smoothstep(0.12, 0.34, temp));
                    fc = lerp(fc, float3(2.3, 0.95, 0.12), smoothstep(0.36, 0.62, temp));
                    fc = lerp(fc, float3(3.4, 2.8, 1.5), smoothstep(0.7, 0.95, temp));
                    c = lerp(c, fc, burn);
                    col += (1.0 - A) * a * c;
                    A += (1.0 - A) * a;
                    if (A > 0.985) break;
                    t += ds;
                }
                if (A < 0.004) discard;
                return half4(col, A) * _Base.w;
            }
            ENDHLSL
        }
    }
}
