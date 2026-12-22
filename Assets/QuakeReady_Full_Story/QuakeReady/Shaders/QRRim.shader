// A shell of light for the spells (shock waves, a dome of frost, the edge of the black hole):
// the ball is clear in the middle and glows at its edge, the colour is ADDED to what is behind it.
// Same _TintColor as QuakeReady/Additive; _Power makes the glowing edge thinner.
Shader "QuakeReady/Rim"
{
    Properties
    {
        _TintColor ("Tint", Color) = (0.5, 0.5, 0.5, 0.5)
        _Power ("Edge", Float) = 2.5
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Blend SrcAlpha One
        ZWrite Off
        Cull Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _TintColor;
                float _Power;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
                float3 viewWS : TEXCOORD1;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.viewWS = _WorldSpaceCameraPos.xyz - positionWS;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float facing = abs(dot(normalize(i.normalWS), normalize(i.viewWS)));
                float edge = pow(saturate(1.0 - facing), _Power);
                return half4(2.0 * _TintColor.rgb, saturate(2.0 * _TintColor.a * edge));
            }
            ENDHLSL
        }
    }
}
