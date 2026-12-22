// The glow of an explosion: one great ball of fire, worked out through its whole depth along every line of sight
// (36 steps), not drawn on a picture. It is white at first, climbs, flattens into a cap on a stem and cools to a crust.
// The mesh is a card that only says which part of the view to work out; it stands between the eye and the fire.
// The technique follows "Small Magic" by @blendi (MIT licence); see QRMagic.hlsl.
Shader "QuakeReady/Fireball"
{
    Properties
    {
        _C ("Centre of the blast (world)", Vector) = (0, 0, 0, 0)
        _Ball ("Width of the fire, its height, its age, strength", Vector) = (1, 1, 0, 1)
    }

    SubShader
    {
        Tags { "Queue" = "Transparent+5" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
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
                float4 _C;
                float4 _Ball;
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
                float3 eye = _WorldSpaceCameraPos.xyz;
                float2 toEye = eye.xz - _C.xz + float2(1e-4, 0.0);
                float dist = length(toEye);
                float2 f = toEye / dist, r = float2(-f.y, f.x);
                float top = _Ball.y + _Ball.x * 1.25, Rb = max(_Ball.x * 1.75, top * 0.5 + 0.5);
                float nearK = clamp(dist - 1.2, 0.0, Rb);
                float3 w = _C.xyz + float3(f.x, 0.0, f.y) * nearK + float3(r.x, 0.0, r.y) * v.positionOS.x * (Rb * 1.2 + 1.0)
                         + float3(0.0, -1.0 + v.positionOS.y * (top * 0.5 + Rb * 1.2 + 2.0), 0.0);
                o.w = w;
                o.positionCS = TransformWorldToHClip(w);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float R = _Ball.x, H = _Ball.y, age = _Ball.z;
                float3 ro = _WorldSpaceCameraPos.xyz, rd = normalize(i.w - ro);
                float top = H + R * 1.25, Rb = max(R * 1.75, top * 0.5 + 0.5);
                float3 oc = ro - (_C.xyz + float3(0.0, top * 0.5, 0.0));
                float b = dot(oc, rd), h = b * b - (dot(oc, oc) - Rb * Rb);
                if (h < 0.0) discard;
                h = sqrt(h);
                float t0 = max(-b - h, 0.0), t1 = -b + h;
                if (t1 <= t0) discard;
                const int N = 36;
                float dt = (t1 - t0) / float(N), j = frac(sin(dot(i.positionCS.xy, float2(12.9898, 78.233))) * 43758.5453);
                // how far it has turned from a ball into a cap on a stem; how hot it still is; at the very first it is smooth
                float m = smoothstep(0.5, 2.6, age), hot = exp(-age * 0.33), calm = smoothstep(0.0, 0.4, age);
                float3 cc = _C.xyz + float3(0.0, H, 0.0), col = float3(0.0, 0.0, 0.0);
                float A = 0.0;
                float3 day = _MainLightColor.rgb * 0.8 + float3(0.22, 0.25, 0.31);
                [loop]
                for (int s = 0; s < N; s++)
                {
                    float3 p = ro + rd * (t0 + (float(s) + j) * dt);
                    if (p.y < _C.y - 0.3) continue;
                    float3 q = (p - cc) / R;
                    float rad = length(q.xz);
                    // the cap: a ball, pressed flatter as it climbs, hollowed underneath so that its rim rolls under
                    float cap = 1.0 - length(q * float3(1.0, 1.0 + 0.45 * m, 1.0));
                    cap -= m * 0.9 * smoothstep(-0.05, -0.6, q.y) * (1.0 - smoothstep(0.25, 0.85, rad));
                    // the stem: from the ground up into the cap, wider at its foot
                    float3 st = p - _C.xyz;
                    float sr = R * (0.2 + 0.3 * exp(-st.y / (R * 0.35)));
                    float d = max(cap, (1.0 - length(st.xz) / sr) * step(st.y, H) * m * 0.7);
                    if (d < -0.5) continue;
                    // it boils: big rolls and smaller ones on those, all going up through it
                    float n1 = qrNoise3(q * 2.1 + float3(0.0, -age * 0.45, 0.0)), n2 = qrNoise3(q * 5.2 + float3(1.7, -age * 0.8, 4.1));
                    float dd = d + ((n1 - 0.5) * 0.6 + (n2 - 0.5) * 0.25) * calm;
                    if (dd <= 0.0) continue;
                    float facing = dot(normalize(q + float3(0.0, 0.3, 0.0)), -rd);
                    float temp = clamp(0.5 + dd * 1.3 + ((n2 - 0.5) * 1.5 + (n1 - 0.5) * 0.8 + (qrNoise3(q * 11.0 + float3(3.1, -age * 1.3, 0.7)) - 0.5) * 0.7) * calm + 0.3 * (facing - 0.55) + 0.12 * q.y, 0.0, 1.3) * hot + (1.0 - calm);
                    float3 c = lerp(float3(0.045, 0.03, 0.04), float3(0.34, 0.29, 0.31), clamp(0.45 + 0.4 * q.y + (n1 - 0.5) * 0.8, 0.0, 1.0)) * day;
                    c += float3(1.0, 0.32, 0.05) * hot * 0.5 * smoothstep(0.3, -0.9, q.y);
                    // painted in a few tones: smoke, a dull red, red, orange and a white heart
                    c = lerp(c, float3(0.5, 0.035, 0.01), smoothstep(0.1, 0.13, temp));
                    c = lerp(c, float3(1.6, 0.22, 0.03), smoothstep(0.25, 0.29, temp));
                    c = lerp(c, float3(2.2, 1.0, 0.12), smoothstep(0.45, 0.5, temp));
                    c = lerp(c, float3(3.4, 2.8, 1.5), smoothstep(0.7, 0.76, temp));
                    float a = smoothstep(0.0, 0.1, dd) * min(1.0, dt / (0.2 * R));
                    col += (1.0 - A) * a * c;
                    A += (1.0 - A) * a;
                    if (A > 0.985) break;
                }
                if (A < 0.004) discard;
                return half4(col, A) * _Ball.w;
            }
            ENDHLSL
        }
    }
}
