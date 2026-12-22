// Two things a great spell does to the whole picture, drawn on a sheet right in front of the eye:
//   ink   the instant an explosion lands the world is black and white and nothing else, with rays from the place
//   pull  as the black hole shuts, the picture is drawn out toward it
// It needs the camera's copy of its picture (URP "Opaque Texture").
// The idea follows "Small Magic" by @blendi (MIT licence); see QRMagic.hlsl.
Shader "QuakeReady/Screen"
{
    Properties
    {
        _Fx ("Ink (1, -1 or 0), pull 0-1, place on the screen x, y", Vector) = (0, 0, 0.5, 0.5)
    }

    SubShader
    {
        Tags { "Queue" = "Overlay" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        ZTest Always
        Cull Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Fx;
            CBUFFER_END

            #include "QRMagic.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 screen : TEXCOORD0;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = float4(v.positionOS.xy, 0.5, 1.0);        // the sheet covers the whole screen, wherever the object is
                float4 s = o.positionCS * 0.5;
                s.xy = float2(s.x, s.y * _ProjectionParams.x) + s.w;
                s.zw = o.positionCS.zw;
                o.screen = s;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 uv = i.screen.xy / i.screen.w;
                float3 c = SampleSceneColor(uv);
                // drawn out toward the place (nothing changes when the pull is 0)
                float2 to = (_Fx.zw - uv) * _Fx.y;
                float hj = frac(52.9829189 * frac(dot(i.positionCS.xy, float2(0.06711056, 0.00583715))));
                float3 acc = c;
                for (int n = 0; n < 10; n++) acc += SampleSceneColor(uv + to * (float(n) + hj) * 0.1);
                c = acc / 11.0;
                float alpha = saturate(_Fx.y * 4.0);
                if (_Fx.x != 0.0)
                {
                    float aspect = _ScreenParams.x / _ScreenParams.y;
                    float2 d = (uv - _Fx.zw) * float2(aspect, 1.0);
                    float sl = length(d), sa = atan2(d.y, d.x);
                    float lum = dot(c, float3(0.3, 0.59, 0.11));
                    float k = smoothstep(0.34, 0.4, lum);
                    // rays from the place, and the place itself
                    float ray = qrNoise(float2(sa * 9.0, 1.7)) * 0.6 + qrNoise(float2(sa * 23.0, 5.3)) * 0.4;
                    k = max(k, smoothstep(0.6, 0.64, ray) * smoothstep(0.05, 0.2, sl));
                    k = max(k, 1.0 - smoothstep(0.0, 0.006, sl - (_Fx.x > 0.0 ? 0.07 : 0.13)));
                    c = _Fx.x > 0.0 ? float3(k, k, k) : float3(1.0 - k, 1.0 - k, 1.0 - k);
                    alpha = 1.0;
                }
                if (alpha < 0.004) discard;
                return half4(c, alpha);
            }
            ENDHLSL
        }
    }
}
