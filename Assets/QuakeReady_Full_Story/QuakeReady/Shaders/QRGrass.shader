// Grass and flowers of the Act 3 meadow (URP).
// The colour comes from the mesh (dark root, bright tip). The wind bends the blades in the vertex shader.
// Vertex colour alpha = how far a vertex moves in the wind (0 at the root, 1 at the tip).
// Lit by the sun (with its shadows) and the ambient light, with fog. If this shader cannot be used,
// IsekaiWorld falls back to the normal Lit material.
Shader "QuakeReady/Grass"
{
    Properties
    {
        _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        _Override ("Override Colour (alpha = amount)", Color) = (1, 1, 1, 0)
        _Wind ("Wind Strength", Float) = 0.16
        _WindSpeed ("Wind Speed", Float) = 1.5
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }
        Cull Off

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            half4 _Override;
            float _Wind;
            float _WindSpeed;
        CBUFFER_END

        struct Attributes
        {
            float4 positionOS : POSITION;
            half4 color : COLOR;
        };

        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            half4 color : COLOR;
            float3 positionWS : TEXCOORD0;
            half3 ambient : TEXCOORD1;
            half fogFactor : TEXCOORD2;
        };

        Varyings vert(Attributes v)
        {
            Varyings o;
            float3 ws = TransformObjectToWorld(v.positionOS.xyz);
            float t = _Time.y * _WindSpeed;
            float wave = sin(ws.x * 0.33 + t) * 0.55 + sin(ws.z * 0.47 + t * 1.31) * 0.35 + sin((ws.x + ws.z) * 1.9 + t * 2.6) * 0.18;
            float bend = wave * _Wind * v.color.a;
            ws.x += bend;
            ws.z += bend * 0.6;
            o.positionWS = ws;
            o.positionCS = TransformWorldToHClip(ws);
            o.color = v.color;
            o.ambient = SampleSH(half3(0.0, 1.0, 0.0));
            o.fogFactor = ComputeFogFactor(o.positionCS.z);
            return o;
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog

            half4 frag(Varyings i) : SV_Target
            {
                half3 albedo = i.color.rgb * _BaseColor.rgb;
                albedo = lerp(albedo, _Override.rgb * (0.55 + 0.45 * i.color.a), _Override.a);
                half shadow = MainLightRealtimeShadow(TransformWorldToShadowCoord(i.positionWS));
                half3 light = i.ambient + _MainLightColor.rgb * (0.72 * shadow);
                half3 c = albedo * light;
                c = MixFog(c, i.fogFactor);
                return half4(c, 1.0);
            }
            ENDHLSL
        }

        // depth pre-pass (needed when the renderer uses depth priming or a depth texture)
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment fragDepth

            half fragDepth(Varyings i) : SV_Target
            {
                return i.positionCS.z;
            }
            ENDHLSL
        }

        // depth + normals pre-pass (used by ambient occlusion): the grass counts as "pointing up"
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment fragNormals

            half4 fragNormals(Varyings i) : SV_Target
            {
                return half4(0.0, 1.0, 0.0, 0.0);
            }
            ENDHLSL
        }
    }
}
