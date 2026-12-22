// The circle of runes a spell draws (in the sky, on the ground, in front of the staff).
// It is written from the rim inward by a bright point, its parts turn against one another, and its light is ADDED to what is behind it.
// The design of the circle follows "Small Magic" by @blendi (MIT licence); see QRMagic.hlsl.
Shader "QuakeReady/Sigil"
{
    Properties
    {
        _Runes ("Runes (8 x 4 signs)", 2D) = "black" {}
        _Tint ("Colour of the lines", Vector) = (1, 1, 1, 1)
        _Hot ("Colour where lines cross", Vector) = (1, 1, 1, 1)
        _Shape ("Corners, turning speed, written 0-1, brightness", Vector) = (6, 0.5, 1, 1)
        _Extra ("Inner hole 0-1, glow of the rim, small 0/1, start angle", Vector) = (0, 1, 0, 0)
        [Enum(UnityEngine.Rendering.CompareFunction)] _ZTest ("Depth test", Float) = 4
    }

    SubShader
    {
        Tags { "Queue" = "Transparent+20" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Blend One One
        ZWrite Off
        ZTest [_ZTest]
        Cull Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_Runes);
            SAMPLER(sampler_Runes);

            CBUFFER_START(UnityPerMaterial)
                float4 _Runes_ST;
                float4 _Tint;
                float4 _Hot;
                float4 _Shape;
                float4 _Extra;
                float _ZTest;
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
                float r = length(i.c);
                if (r > 1.0 || r < _Extra.x) discard;
                float px = length(fwidth(i.c));
                float I = qrSigil(TEXTURE2D_ARGS(_Runes, sampler_Runes), i.c, _Shape.x, _Time.y * _Shape.y + _Extra.w, _Shape.z, px);
                // small in the eye (the circle at the staff): only its strong lines are kept
                float rim = exp(-(r - 0.94) * (r - 0.94) * 400.0);
                I = lerp(I, max(I - 0.22, 0.0) * 0.95 + 0.06 * rim, _Extra.z);
                float3 col = _Tint.rgb * min(I, 1.6) + _Hot.rgb * max(I - 0.8, 0.0);
                // a glow of its own along the rim, and a faint light across it
                col += _Tint.rgb * (0.16 * rim + 0.045 * (1.0 - r)) * _Extra.y * smoothstep(0.0, 0.3, _Shape.z) * (1.0 - _Extra.z);
                return half4(col * _Shape.w, 1.0);
            }
            ENDHLSL
        }
    }
}
