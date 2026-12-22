// A stroke of lightning that comes straight down to a place: it wanders, jogs, and two forks leave it on the way and die out.
// The mesh is a card that turns to the eye; the object stands on the place that is struck.
// The technique follows "Small Magic" by @blendi (MIT licence); see QRMagic.hlsl.
Shader "QuakeReady/Strike"
{
    Properties
    {
        _Tint ("Colour", Vector) = (2.4, 2.8, 4, 1)
        _Strike ("Brightness, number of its own, height, half width", Vector) = (1, 0, 34, 9)
    }

    SubShader
    {
        Tags { "Queue" = "Transparent+40" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Blend One One
        ZWrite Off
        Cull Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Tint;
                float4 _Strike;
            CBUFFER_END

            #include "QRMagic.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 p : TEXCOORD0;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 foot = TransformObjectToWorld(float3(0.0, 0.0, 0.0));
                float2 f = normalize(_WorldSpaceCameraPos.xz - foot.xz + float2(1e-4, 0.0)), r = float2(-f.y, f.x);
                o.p = float2(v.positionOS.x * _Strike.w, v.positionOS.y * _Strike.z);
                o.positionCS = TransformWorldToHClip(foot + float3(r.x, 0.0, r.y) * o.p.x + float3(0.0, o.p.y, 0.0));
                return o;
            }

            // where the stroke is at each height: it wanders, and jogs, and comes to the place exactly
            float Path(float y, float s)
            {
                return ((qrNoise(float2(y * 0.3, s)) - 0.5) * 6.0 + (qrNoise(float2(y * 1.3, s + 7.0)) - 0.5) * 1.8 + (qrNoise(float2(y * 4.5, s + 3.0)) - 0.5) * 0.5) * smoothstep(0.0, 8.0, y);
            }

            half4 frag(Varyings i) : SV_Target
            {
                float seed = _Strike.y;
                float px = Path(i.p.y, seed), d = abs(i.p.x - px);
                float I = exp(-d * d * 70.0) * 3.0 + exp(-d * 2.4) * 0.45;
                for (int k = 0; k < 2; k++)
                {
                    float fk = float(k), y0 = (12.0 + 11.0 * frac(seed * (7.0 + fk * 3.0))) * _Strike.z / 34.0, side = fk < 0.5 ? 1.0 : -1.0, below = y0 - i.p.y;
                    if (below > 0.0 && below < 10.0)
                    {
                        float db = abs(i.p.x - (px + side * below * 0.42 + (qrNoise(float2(i.p.y * 1.2, seed + 20.0 + fk * 9.0)) - 0.5) * 1.6 * smoothstep(0.0, 3.0, below)));
                        I += (exp(-db * db * 110.0) * 1.5 + exp(-db * 3.5) * 0.18) * (1.0 - below / 10.0);
                    }
                }
                // it fades out at the sides of the card
                I *= 1.0 - smoothstep(0.75, 1.0, abs(i.p.x) / _Strike.w);
                return half4(_Tint.rgb * I * _Strike.x, 1.0);
            }
            ENDHLSL
        }
    }
}
