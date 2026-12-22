// The black hole itself: nothing. It has no light of its own, so it is shown by what it does to the light of other things:
// what is behind it is seen bent round it, and the last light that gets round it is a thin bright ring at its edge.
// The mesh is a square that always faces the eye. The object's scale = the radius of the hole; the square reaches 6 radii.
// _Lens.x = 1 when the camera keeps a copy of its picture (URP "Opaque Texture"); with 0 only the black ball and the ring are drawn.
// The technique follows "Small Magic" by @blendi (MIT licence); see QRMagic.hlsl.
Shader "QuakeReady/HoleLens"
{
    Properties
    {
        _Lens ("Bend the picture 0/1, strength 0-1.6, -, -", Vector) = (0, 1, 0, 0)
    }

    SubShader
    {
        Tags { "Queue" = "Transparent-60" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Blend One OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Lens;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 c : TEXCOORD0;
                float4 screen : TEXCOORD1;
                float4 middle : TEXCOORD2;
            };

            // where a point is on the screen (divide xy by w)
            float4 ScreenOf(float4 cs)
            {
                float4 o = cs * 0.5;
                o.xy = float2(o.x, o.y * _ProjectionParams.x) + o.w;
                o.zw = cs.zw;
                return o;
            }

            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 origin = TransformObjectToWorld(float3(0.0, 0.0, 0.0));
                float radius = length(float3(UNITY_MATRIX_M[0][0], UNITY_MATRIX_M[1][0], UNITY_MATRIX_M[2][0]));
                float2 c = (v.uv * 2.0 - 1.0) * 6.0;
                // a square that faces the eye
                float3 right = UNITY_MATRIX_V[0].xyz, up = UNITY_MATRIX_V[1].xyz;
                float3 w = origin + (right * c.x + up * c.y) * radius;
                o.positionCS = TransformWorldToHClip(w);
                o.c = c;
                o.screen = ScreenOf(o.positionCS);
                o.middle = ScreenOf(TransformWorldToHClip(origin));
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float hl = length(i.c);
                if (hl > 6.0) discard;
                float px = fwidth(hl) + 1e-4;
                float power = _Lens.y;
                float2 uv = i.screen.xy / i.screen.w, mid = i.middle.xy / max(i.middle.w, 1e-4);
                // the picture behind it, pulled toward the hole: most right at its edge, nothing at 6 radii
                float fall = 1.0 - smoothstep(1.5, 6.0, hl);
                float2 at = clamp(mid + (uv - mid) * (1.0 - fall * min(power, 1.0) / max(hl * hl, 0.3)), 0.001, 0.999);
                float3 behind = SampleSceneColor(at);
                float outside = smoothstep(1.0 - px, 1.0 + px, hl);
                float ho = (hl - 1.07) / (0.04 + px);
                float3 ring = (float3(3.4, 2.9, 2.4) * exp(-ho * ho) + float3(0.45, 0.25, 1.0) * exp(-max(hl - 1.0, 0.0) / 0.7) * 0.3 * step(1.0, hl)) * min(power, 1.0);
                // with the picture: it replaces what is there (bent). Without it: a black ball with its ring, laid over what is there.
                float3 col = lerp(ring, behind * outside + ring, _Lens.x);
                float alpha = lerp(1.0 - outside, saturate(fall * 6.0), _Lens.x) * saturate(power * 3.0);
                return half4(col * lerp(1.0, alpha, _Lens.x) , alpha);
            }
            ENDHLSL
        }
    }
}
