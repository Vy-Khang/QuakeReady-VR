// What pours from the staff while a spell works: one stream from the crystal to the place, widening as it goes,
// with brighter streams running along inside it, away from the staff. It is a ribbon that always faces the eye. It can arc.
// The technique follows "Small Magic" by @blendi (MIT licence); see QRMagic.hlsl.
// Mesh: a ribbon, POSITION = (0-1 along it, -1 or 1 across it, 0).
Shader "QuakeReady/Stream"
{
    Properties
    {
        _A ("From (world)", Vector) = (0, 0, 0, 0)
        _B ("To (world)", Vector) = (0, 0, 1, 0)
        _Wide ("Width at the staff, width at the end, lift in the middle, strength", Vector) = (0.03, 0.5, 0, 1)
        _Col ("Colour", Vector) = (1, 1, 1, 1)
        _Col2 ("Colour of the bright streams", Vector) = (1, 1, 1, 1)
    }

    SubShader
    {
        Tags { "Queue" = "Transparent+30" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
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
                float4 _A;
                float4 _B;
                float4 _Wide;
                float4 _Col;
                float4 _Col2;
            CBUFFER_END

            #include "QRMagic.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 uv : TEXCOORD0;
            };

            float3 At(float t) { return lerp(_A.xyz, _B.xyz, t) + float3(0.0, _Wide.z * 4.0 * t * (1.0 - t), 0.0); }

            Varyings vert(Attributes v)
            {
                Varyings o;
                float t = v.positionOS.x, len = distance(_A.xyz, _B.xyz);
                float3 p = At(t), along = normalize(At(t + 0.01) - At(t - 0.01));
                float3 across = normalize(cross(along, _WorldSpaceCameraPos.xyz - p) + float3(0.0, 1e-5, 0.0));
                // it wavers a little as it goes, more the farther from the staff
                p += across * (v.positionOS.y * lerp(_Wide.x, _Wide.y, pow(t, 0.8)) + sin(t * len * 1.3 - _Time.y * 9.0) * 0.04 * t * len * 0.2);
                o.uv = float3(v.positionOS.y, t, len);
                o.positionCS = TransformWorldToHClip(p);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float now = _Time.y, u = i.uv.x, v = i.uv.y * i.uv.z;
                // streams within it, running away from the staff, that wind about one another
                float wind = (qrNoise(float2(v * 0.45 - now * 2.2, 3.0)) - 0.5) * 2.4;
                float s1 = qrNoise(float2(u * 3.2 + wind, v * 0.6 - now * 8.0)), s2 = qrNoise(float2(u * 7.5 - wind, v * 1.5 - now * 13.0));
                float core = pow(max(1.0 - u * u, 0.0), 1.5);
                float body = core * (0.22 + 1.2 * s1 * s1 + 0.6 * s2 * s2 * core);
                float ends = smoothstep(0.0, 0.04, i.uv.y) * (1.0 - smoothstep(0.82, 1.0, i.uv.y));
                return half4(lerp(_Col.rgb, _Col2.rgb, smoothstep(0.3, 0.75, s1)) * body * ends * _Wide.w, 1.0);
            }
            ENDHLSL
        }
    }
}
