// Material de edificios y objetos del modo Arcade. La textura se proyecta desde el
// mundo (triplanar) porque los modelos no traen UV.
Shader "Posuying/Arcade Superficie"
{
    Properties
    {
        [MainTexture] _BaseMap ("Textura", 2D) = "white" {}
        [Normal] _BumpMap ("Relieve", 2D) = "bump" {}
        [MainColor] _BaseColor ("Tinte", Color) = (1,1,1,1)
        _Escala ("Repeticiones por metro", Float) = 0.5
        _Relieve ("Fuerza del relieve", Range(0,2)) = 1
        _Brillo ("Brillo", Range(0,1)) = 0.15
        _Metal ("Metalico", Range(0,1)) = 0
        _Realce ("Claridad (es un juego de noche)", Range(0.5,4)) = 1.6
        _Manchas ("Manchas grandes", Range(0,1)) = 0.35
        [Toggle] _Local ("Pegada al objeto (lo que se mueve)", Float) = 0
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Caras ocultas", Float) = 2
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }

        HLSLINCLUDE
        #include "ArcadeComun.hlsl"
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            float _Escala;
            half _Relieve, _Brillo, _Metal, _Manchas, _Cull, _Realce, _Local;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull [_Cull]
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex VertLuz
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile _ _FORWARD_PLUS
            #pragma multi_compile_fog

            half4 Frag(Variantes i) : SV_Target
            {
                half3 color, normal;
                float3 lugar = i.posicionWS;
                half3 nGeo = normalize(i.normalWS);
                UNITY_BRANCH if (_Local > 0.5)
                {
                    float3x3 m = (float3x3)UNITY_MATRIX_M;
                    float3 tam = float3(length(m._m00_m10_m20), length(m._m01_m11_m21), length(m._m02_m12_m22));
                    lugar = TransformWorldToObject(i.posicionWS) * tam;
                    nGeo = normalize(mul(nGeo, m) / tam);
                }
                float3 p = lugar * _Escala;
                Triplanar(TEXTURE2D_ARGS(_BaseMap, sampler_BaseMap), TEXTURE2D_ARGS(_BumpMap, sampler_BumpMap),
                          p, nGeo, _Relieve, color, normal);
                UNITY_BRANCH if (_Local > 0.5)
                {
                    float3x3 m = (float3x3)UNITY_MATRIX_M;
                    float3 tam = float3(length(m._m00_m10_m20), length(m._m01_m11_m21), length(m._m02_m12_m22));
                    normal = normalize(mul(m, normal / tam));
                }
                // La misma textura muy ampliada rompe la repeticion y hace de suciedad
                float2 g = (lugar.xz + lugar.y) * _Escala * 0.13;
                half mancha = dot(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, g).rgb, half3(0.33, 0.34, 0.33));
                color *= lerp(1, 0.55 + mancha * 0.9, _Manchas) * _BaseColor.rgb;
                color = min(color * _Realce, 0.8);
                half brillo = _Brillo;
                // Las puertas se mueven y tienen dos caras: se quedan secas
                UNITY_BRANCH if (_Local < 0.5) Mojar(i.posicionWS, nGeo, 0, 0.8, color, normal, brillo);
                return Iluminar(i, color, normal, brillo, _Metal);
            }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0 Cull [_Cull]
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex VertSombra
            #pragma fragment FragNada
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On ColorMask R Cull [_Cull]
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex VertLuz
            #pragma fragment FragProfundidad
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On Cull [_Cull]
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex VertLuz
            #pragma fragment FragNormales
            ENDHLSL
        }
    }
}
