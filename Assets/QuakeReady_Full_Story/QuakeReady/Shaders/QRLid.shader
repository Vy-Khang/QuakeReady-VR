// The lid of cloud that winds itself up over the tornado: dark, with arms that wind in toward the middle; the whole turns.
// It is lit from below by fire and from within by lightning.
// The technique follows "Small Magic" by @blendi (MIT licence); see QRMagic.hlsl.
// Mesh: a flat square with UV 0-1.
Shader "QuakeReady/Lid"
{
    Properties
    {
        _Lid ("Brightness 0-1, fire 0-1, flash 0-1, how far grown 0-1", Vector) = (1, 0, 0, 1)
    }

    SubShader
    {
        Tags { "Queue" = "Transparent+6" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Lid;
            CBUFFER_END

            #include "QRMagic.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 c : TEXCOORD0;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.c = v.uv * 2.0 - 1.0;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float now = _Time.y, r = length(i.c);
                if (r > 1.0) discard;
                float a = atan2(i.c.y, i.c.x) - now * 0.3 + r * 5.0;
                float2 cs = float2(cos(a), sin(a));
                float n = qrNoise3(float3(cs * 1.5, r * 5.0)) * 0.5 + qrNoise3(float3(cs * 3.4 + 3.0, r * 11.0 - now * 0.12)) * 0.3 + qrNoise(i.c * 13.0 + now * 0.06) * 0.2;
                // thick in the middle, torn at the rim; it grows outward as it gathers
                float reach = _Lid.w * 1.05, cover = smoothstep(0.0, 0.14, n + (reach - r) * 1.6 - 0.45);
                float3 c = lerp(float3(0.07, 0.09, 0.16), float3(0.2, 0.25, 0.36), smoothstep(0.36, 0.54, n));
                c = lerp(c, float3(0.42, 0.47, 0.57), smoothstep(0.56, 0.74, n));
                c *= _MainLightColor.rgb * 0.6 + float3(0.34, 0.38, 0.47);
                c += float3(1.9, 0.6, 0.1) * _Lid.y * (1.0 - smoothstep(0.0, 0.55, r)) * (0.3 + 0.7 * n);
                c += float3(0.9, 1.0, 1.7) * _Lid.z * smoothstep(0.4, 0.8, n) * (1.0 - r) * 1.6;
                float alpha = cover * (1.0 - smoothstep(0.85, 1.0, r)) * _Lid.x;
                if (alpha < 0.01) discard;
                return half4(c, alpha);
            }
            ENDHLSL
        }
    }
}
