// Sky of the Act 3 world (URP skybox): a soft gradient, a glowing sun and slowly drifting clouds made of noise.
// _SkyTint is the colour straight above; the game changes it for the sunset and for the big spells.
// If this shader cannot be used, the builder falls back to Unity's Skybox/Procedural.
Shader "QuakeReady/Sky"
{
    Properties
    {
        _SkyTint ("Zenith Colour", Color) = (0.24, 0.48, 0.92, 1)
        _HorizonColor ("Horizon Colour", Color) = (0.80, 0.89, 0.97, 1)
        _GroundColor ("Below the Horizon", Color) = (0.62, 0.72, 0.70, 1)
        _SunColor ("Sun Colour", Color) = (1.0, 0.92, 0.72, 1)
        _SunDir ("Direction to the Sun", Vector) = (0.42, 0.67, 0.61, 0)
        _CloudColor ("Cloud Colour", Color) = (1, 1, 1, 1)
        _CloudShade ("Cloud Shadow Colour", Color) = (0.70, 0.74, 0.88, 1)
        _Cover ("Cloud Cover", Range(0, 1)) = 0.5
        _Exposure ("Exposure", Float) = 1
    }

    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" }
        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _SkyTint;
                half4 _HorizonColor;
                half4 _GroundColor;
                half4 _SunColor;
                float4 _SunDir;
                half4 _CloudColor;
                half4 _CloudShade;
                float _Cover;
                float _Exposure;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 dir : TEXCOORD0;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.dir = v.positionOS.xyz;
                return o;
            }

            float hash21(float2 p)
            {
                return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453);
            }

            float noise2(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = hash21(i);
                float b = hash21(i + float2(1.0, 0.0));
                float c = hash21(i + float2(0.0, 1.0));
                float d = hash21(i + float2(1.0, 1.0));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            float fbm(float2 p)
            {
                float v = 0.0;
                float a = 0.5;
                for (int k = 0; k < 5; k++)
                {
                    v += a * noise2(p);
                    p = p * 2.03 + 17.7;
                    a *= 0.5;
                }
                return v;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 d = normalize(i.dir);
                float up = d.y;
                float upClamped = saturate(up);

                // gradient: horizon haze -> zenith, and a soft ground colour below
                half3 horizon = lerp(_SkyTint.rgb, _HorizonColor.rgb, 0.75);
                half3 col = lerp(horizon, _SkyTint.rgb, sqrt(upClamped));

                // sun: a small bright disc and a wide glow
                float3 s = normalize(_SunDir.xyz);
                float sd = saturate(dot(d, s));
                float sd2 = sd * sd;
                float sd8 = sd2 * sd2 * sd2 * sd2;
                float sd64 = sd8 * sd8 * sd8 * sd8 * sd8 * sd8 * sd8 * sd8;
                float disc = smoothstep(0.9992, 0.9997, sd);
                col += _SunColor.rgb * (disc * 3.0 + sd64 * sd64 * 0.5 + sd8 * 0.22);

                // clouds: noise on a flat layer far above
                float2 uv = d.xz / (abs(up) + 0.16) * 0.62 + _Time.y * float2(0.004, 0.002);
                float n = fbm(uv);
                float edge = lerp(0.72, 0.38, _Cover);
                float dens = smoothstep(edge, edge + 0.11, n) * smoothstep(0.0, 0.16, up);
                float lit = saturate((n - fbm(uv + s.xz * 0.18)) * 3.0 + 0.55);
                half3 cloud = lerp(_CloudShade.rgb, _CloudColor.rgb, lit);
                cloud = lerp(cloud, horizon, saturate(1.0 - up * 3.0) * 0.5);
                cloud += _SunColor.rgb * (sd8 * 0.25);
                cloud *= lerp(half3(1.0, 1.0, 1.0), _SkyTint.rgb * 1.6, 0.25);
                col = lerp(col, cloud, dens * 0.95);

                // far mountains: two rows of pale blue ridges that stand in the haze along the horizon
                float flatLen = max(length(d.xz), 0.0001);
                float2 around = d.xz / flatLen;
                float elev = up / flatLen;
                float ridgeFar = 0.07 + 0.2 * fbm(around * 2.3 + 5.0);
                float ridgeNear = 0.035 + 0.13 * fbm(around * 3.9 + 11.0);
                half3 farCol = lerp(horizon, _SkyTint.rgb * 0.85 + 0.08, 0.5);
                half3 nearCol = lerp(horizon, _SkyTint.rgb * 0.6 + 0.04, 0.7);
                float hazeFar = saturate(elev / max(ridgeFar, 0.001));
                float hazeNear = saturate(elev / max(ridgeNear, 0.001));
                col = lerp(col, lerp(horizon, farCol, 0.35 + 0.65 * hazeFar), smoothstep(ridgeFar + 0.004, ridgeFar - 0.004, elev));
                col = lerp(col, lerp(horizon, nearCol, 0.3 + 0.7 * hazeNear), smoothstep(ridgeNear + 0.003, ridgeNear - 0.003, elev));
                col = lerp(col, _GroundColor.rgb, saturate(-up * 8.0));

                return half4(col * _Exposure, 1.0);
            }
            ENDHLSL
        }
    }
}
