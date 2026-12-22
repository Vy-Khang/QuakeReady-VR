// The disc that turns round the black hole: what it has taken, white at its inner edge and dying outward through gold and rose
// to violet, faster the nearer in, so that it is drawn out into streaks. Painted in a few tones.
// The technique follows "Small Magic" by @blendi (MIT licence); see QRMagic.hlsl.
// Mesh: a flat square with UV 0-1. The object's scale = the radius of the hole.
Shader "QuakeReady/HoleDisc"
{
    Properties
    {
        _Disc ("How far it has turned, brightness 0-1, inner edge, outer edge (in radii)", Vector) = (0, 1, 1.35, 4.4)
    }

    SubShader
    {
        Tags { "Queue" = "AlphaTest+14" "RenderType" = "TransparentCutout" "IgnoreProjector" = "True" }
        Cull Off
        ZWrite On

        Pass
        {
            Name "HoleDisc"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Disc;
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
                float3 w : TEXCOORD1;
                float3 along : TEXCOORD2;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                // the square is stretched to the outer edge of the disc
                float3 p = float3(v.positionOS.x, 0.0, v.positionOS.z) * 2.0 * _Disc.w;
                o.c = (v.uv * 2.0 - 1.0) * _Disc.w;
                o.w = TransformObjectToWorld(p);
                // the way the disc moves at this place (for the brighter side that comes toward the eye)
                float3 side = float3(-p.z, 0.0, p.x);
                o.along = TransformObjectToWorldDir(side + float3(1e-4, 0.0, 0.0));
                o.positionCS = TransformWorldToHClip(o.w);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float r = length(i.c), u = (r - _Disc.z) / (_Disc.w - _Disc.z);
                if (u < 0.0 || u > 1.0) discard;
                // it turns faster the nearer in
                float a = atan2(i.c.y, i.c.x) + _Disc.x * 3.2 / pow(r, 1.5);
                float2 ring = float2(cos(a), sin(a));
                float n = qrNoise3(float3(ring * 1.3, r * 2.2)) * 0.5 + qrNoise3(float3(ring * 3.1 + 5.0, r * 5.0)) * 0.32 + qrNoise3(float3(ring * 7.0 + 9.0, r * 11.0)) * 0.18;
                float toward = 1.0 + 0.35 * dot(normalize(i.along), normalize(_WorldSpaceCameraPos.xyz - i.w));
                // hottest at its inner edge, dying outward in streaks
                float t = (1.0 - u) * (0.28 + 1.45 * n) * toward;
                float3 c = lerp(float3(0.16, 0.05, 0.62), float3(0.75, 0.22, 1.5), smoothstep(0.2, 0.26, t));
                c = lerp(c, float3(2.8, 1.5, 0.45), smoothstep(0.36, 0.43, t));
                c = lerp(c, float3(4.4, 4.0, 3.4), smoothstep(0.62, 0.72, t));
                float alpha = smoothstep(0.1, 0.17, t) * smoothstep(0.0, 0.04, u) * _Disc.y;
                // its thin outer part is drawn in points (no blending: it stays solid and hides what is behind it)
                float dither = frac(52.9829189 * frac(dot(i.positionCS.xy, float2(0.06711056, 0.00583715))));
                if (alpha < 0.03 + dither * 0.6) discard;
                return half4(c, 1.0);
            }
            ENDHLSL
        }
    }
}
