// Suelo del modo Arcade: asfalto, tierra e hierba segun el color de cada vertice
// (R, G, B) y roca en los cortados.
Shader "Posuying/Arcade Terreno"
{
    Properties
    {
        _Asfalto ("Asfalto", 2D) = "gray" {}
        [Normal] _AsfaltoN ("Asfalto relieve", 2D) = "bump" {}
        _Tierra ("Tierra", 2D) = "gray" {}
        [Normal] _TierraN ("Tierra relieve", 2D) = "bump" {}
        _Hierba ("Hierba", 2D) = "gray" {}
        [Normal] _HierbaN ("Hierba relieve", 2D) = "bump" {}
        _Roca ("Roca", 2D) = "gray" {}
        [Normal] _RocaN ("Roca relieve", 2D) = "bump" {}
        _TinteAsfalto ("Tinte asfalto", Color) = (1,1,1,1)
        _TinteTierra ("Tinte tierra", Color) = (1,1,1,1)
        _TinteHierba ("Tinte hierba", Color) = (1,1,1,1)
        _TinteRoca ("Tinte roca", Color) = (1,1,1,1)
        _Realce ("Claridad (es un juego de noche)", Range(0.5,4)) = 2.4
        _Escala ("Repeticiones por metro", Float) = 0.3
        [Toggle(_CON_MASCARA)] _ConMascara ("Zonas por imagen (Historia) y no por vertice", Float) = 0
        [NoScaleOffset] _Mascara ("Zonas: R asfalto, G tierra, B hierba, A barro", 2D) = "black" {}
        _MascaraZona ("Esquina x, z y 1/tamano x, z", Vector) = (0,0,1,1)
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Caras ocultas", Float) = 2
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }

        HLSLINCLUDE
        #include "ArcadeComun.hlsl"
        TEXTURE2D(_Asfalto); TEXTURE2D(_Tierra); TEXTURE2D(_Hierba); TEXTURE2D(_Roca);
        TEXTURE2D(_AsfaltoN); TEXTURE2D(_TierraN); TEXTURE2D(_HierbaN); TEXTURE2D(_RocaN);
        SAMPLER(sampler_Asfalto); SAMPLER(sampler_AsfaltoN);
        TEXTURE2D(_Mascara); SAMPLER(sampler_Mascara);
        CBUFFER_START(UnityPerMaterial)
            float4 _MascaraZona;
            half4 _TinteAsfalto, _TinteTierra, _TinteHierba, _TinteRoca;
            float _Escala, _Cull, _Realce;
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
            #pragma shader_feature_local_fragment _CON_MASCARA

            #define CAPA(mapa, relieve, tinte, peso) \
                UNITY_BRANCH if (peso > 0.01) \
                { \
                    half3 muestra = SAMPLE_TEXTURE2D_GRAD(mapa, sampler_Asfalto, uv, dx, dy).rgb; \
                    UNITY_BRANCH if (lejos > 0.01) \
                        muestra = lerp(muestra, SAMPLE_TEXTURE2D_GRAD(mapa, sampler_Asfalto, uv2, dx.yx * 0.23, dy.yx * 0.23).rgb, lejos); \
                    color += peso * tinte.rgb * muestra; \
                    ts += peso * UnpackNormal(SAMPLE_TEXTURE2D_GRAD(relieve, sampler_AsfaltoN, uv, dx, dy)); \
                }

            half4 Frag(Variantes i) : SV_Target
            {
                half3 n = normalize(i.normalWS);
                float2 uv = i.posicionWS.xz * _Escala;
                float2 dx = ddx(uv), dy = ddy(uv);
                // De lejos, la textura mas grande: no se nota que se repite
                float2 uv2 = uv.yx * 0.23;
                half lejos = 0.65 * _AspectoB.x * step(0.001, _AspectoA.x) * smoothstep(8, 30, distance(i.posicionWS, _WorldSpaceCameraPos));

                // Bordes irregulares entre suelos, con el dibujo de la propia tierra
                half borde = SAMPLE_TEXTURE2D(_Tierra, sampler_Asfalto, uv * 0.37).r - 0.25;
                #if defined(_CON_MASCARA)
                    half4 zona = SAMPLE_TEXTURE2D(_Mascara, sampler_Mascara, (i.posicionWS.xz - _MascaraZona.xy) * _MascaraZona.zw);
                #else
                    half4 zona = half4(i.color.rgb, 0);
                #endif
                half3 w = saturate(zona.rgb + (zona.rgb > 0.02) * borde * 0.8);
                w = w * w; w *= w;
                w /= max(w.r + w.g + w.b, 1e-4);

                half3 color = 0, ts = 0;
                CAPA(_Asfalto, _AsfaltoN, _TinteAsfalto, w.r)
                CAPA(_Tierra, _TierraN, _TinteTierra, w.g)
                CAPA(_Hierba, _HierbaN, _TinteHierba, w.b)
                half3 normal = normalize(half3(n.x + ts.x, n.y, n.z + ts.y));

                #if defined(_CON_MASCARA)
                    half roca = smoothstep(0.78, 0.62, n.y);   // las rampas de Historia son empinadas
                #else
                    half roca = smoothstep(0.86, 0.72, n.y);
                #endif
                UNITY_BRANCH if (roca > 0.01)
                {
                    half3 cr, nr;
                    Triplanar(TEXTURE2D_ARGS(_Roca, sampler_Asfalto), TEXTURE2D_ARGS(_RocaN, sampler_AsfaltoN),
                              i.posicionWS * 0.28, n, 1.2, cr, nr);
                    color = lerp(color, cr * _TinteRoca.rgb, roca);
                    normal = normalize(lerp(normal, nr, roca));
                }

                half mancha = SAMPLE_TEXTURE2D(_Hierba, sampler_Asfalto, uv * 0.09).g;
                color = min(color * (0.7 + mancha * 0.8) * _Realce, 0.7);
                half barro = zona.a * w.g * (1 - roca);
                color *= 1 - 0.4 * barro;
                half brillo = lerp(0.08, 0.32, max(w.r * (1 - roca), barro));
                Mojar(i.posicionWS, n, w.b * (1 - roca), max(w.r, max(barro, w.g * 0.5)) * (1 - roca), color, normal, brillo);
                return Iluminar(i, color, normal, brillo, 0);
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
