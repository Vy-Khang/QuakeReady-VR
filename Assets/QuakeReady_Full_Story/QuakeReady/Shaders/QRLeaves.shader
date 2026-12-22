// Leaves of the trees, and the far hills (URP).
// The colour comes from the mesh (shade of every leaf) times the tint of the material.
// The light is soft ("wrapped"): the side away from the sun is darker, never black, and the leaves shine a little
// when you look through them toward the sun. The wind moves whole crowns slowly and single leaves quickly.
// The leaves are pictures of twigs on cards (_MainTex); the clear parts of the picture are cut away.
// Vertex colour alpha = how much a vertex moves in the wind, second uv x = the rhythm of that leaf.
// If this shader cannot be used, the trees fall back to the normal Lit material.
Shader "QuakeReady/Leaves"
{
    Properties
    {
        _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        _MainTex ("Picture (alpha = shape)", 2D) = "white" {}
        _Cutoff ("Cut Away Below", Range(0, 1)) = 0.38
        _Override ("Override Colour (alpha = amount)", Color) = (1, 1, 1, 0)
        _Glow ("Glow of the Override Colour", Float) = 0
        _Flutter ("Leaf Flutter", Float) = 0.03
        _Sway ("Crown Sway", Float) = 0.1
        _Ground ("Height of the Ground", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }
        Cull Off

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        TEXTURE2D(_MainTex);
        SAMPLER(sampler_MainTex);

        CBUFFER_START(UnityPerMaterial)
            float4 _MainTex_ST;
            float _Cutoff;
            half4 _BaseColor;
            half4 _Override;
            float _Glow;
            float _Flutter;
            float _Sway;
            float _Ground;
        CBUFFER_END

        struct Attributes
        {
            float4 positionOS : POSITION;
            float3 normalOS : NORMAL;
            half4 color : COLOR;
            float2 uv : TEXCOORD0;
            float2 uv2 : TEXCOORD1;
        };

        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            half4 color : COLOR;
            float3 positionWS : TEXCOORD0;
            half3 normalWS : TEXCOORD1;
            half3 ambient : TEXCOORD2;
            half fogFactor : TEXCOORD3;
            float2 uv : TEXCOORD4;
        };

        // cut away the clear parts of the picture
        half4 Picture(float2 uv)
        {
            half4 tex = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv);
            clip(tex.a - _Cutoff);
            return tex;
        }

        float3 WindPosition(Attributes v)
        {
            float3 ws = TransformObjectToWorld(v.positionOS.xyz);
            float t = _Time.y;
            // the whole crown leans with the wind (more the higher it is)
            float lean = (sin(t * 1.1 + ws.x * 0.11 + ws.z * 0.07) + sin(t * 0.63 + ws.z * 0.13) * 0.6) * _Sway * saturate((ws.y - _Ground) * 0.14);
            ws.x += lean;
            ws.z += lean * 0.6;
            // every leaf trembles in its own rhythm
            float tremble = sin(t * 5.3 + v.uv2.x * 43.0 + ws.x * 1.7) * _Flutter * v.color.a;
            ws.y += tremble;
            ws.x += tremble * 0.7;
            return ws;
        }

        Varyings vert(Attributes v)
        {
            Varyings o;
            float3 ws = WindPosition(v);
            o.positionWS = ws;
            o.positionCS = TransformWorldToHClip(ws);
            o.color = v.color;
            o.uv = v.uv;
            o.normalWS = TransformObjectToWorldNormal(v.normalOS);
            o.ambient = SampleSH(o.normalWS);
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
                half3 n = normalize(i.normalWS);
                Light sun = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                half wrap = saturate(dot(n, sun.direction) * 0.5 + 0.5);
                wrap = wrap * wrap;
                half shadow = lerp(1.0, sun.shadowAttenuation, 0.6);
                half3 albedo = Picture(i.uv).rgb * i.color.rgb * _BaseColor.rgb;
                half3 c = albedo * (i.ambient * 0.85 + sun.color * (wrap * shadow * 1.05));
                // light that comes through the leaves when you look toward the sun
                half3 view = normalize(_WorldSpaceCameraPos - i.positionWS);
                half through = saturate(dot(-view, sun.direction));
                through = through * through * through * 0.4 * shadow;
                c += albedo * half3(1.0, 0.95, 0.45) * through;
                // fire, frost ...
                half3 other = _Override.rgb * (0.55 + 0.6 * wrap);
                c = lerp(c, other, _Override.a) + _Override.rgb * (_Glow * _Override.a);
                c = MixFog(c, i.fogFactor);
                return half4(c, 1.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0

            HLSLPROGRAM
            #pragma vertex vertShadow
            #pragma fragment fragShadow

            float3 _LightDirection;

            Varyings vertShadow(Attributes v)
            {
                Varyings o = (Varyings)0;
                float3 ws = WindPosition(v);
                float3 n = TransformObjectToWorldNormal(v.normalOS);
                float4 cs = TransformWorldToHClip(ApplyShadowBias(ws, n, _LightDirection));
            #if UNITY_REVERSED_Z
                cs.z = min(cs.z, UNITY_NEAR_CLIP_VALUE);
            #else
                cs.z = max(cs.z, UNITY_NEAR_CLIP_VALUE);
            #endif
                o.positionCS = cs;
                o.uv = v.uv;
                return o;
            }

            half4 fragShadow(Varyings i) : SV_Target
            {
                Picture(i.uv);
                return 0;
            }
            ENDHLSL
        }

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
                Picture(i.uv);
                return i.positionCS.z;
            }
            ENDHLSL
        }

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
                Picture(i.uv);
                return half4(normalize(i.normalWS), 0.0);
            }
            ENDHLSL
        }
    }
}
