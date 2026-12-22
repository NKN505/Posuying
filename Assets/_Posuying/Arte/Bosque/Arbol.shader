// Arbol de cerca: tronco con corteza y ramas de tarjetas recortadas (ver ArbolComun.hlsl).
// uv.x < 1: rama; uv.x >= 2: corteza. Asi va todo en una sola llamada de dibujo.
Shader "Posuying/Arbol"
{
    Properties
    {
        [MainTexture] _BaseMap ("Rama", 2D) = "white" {}
        _Corteza ("Corteza", 2D) = "white" {}
        [MainColor] _BaseColor ("Tinte de las ramas", Color) = (1,1,1,1)
        _ColorCorteza ("Tinte de la corteza", Color) = (1,1,1,1)
        _Corte ("Recorte", Range(0,1)) = 0.4
    }
    SubShader
    {
        Tags { "RenderType"="TransparentCutout" "RenderPipeline"="UniversalPipeline" "Queue"="AlphaTest" }
        Cull Off

        HLSLINCLUDE
        #include "ArbolComun.hlsl"
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        TEXTURE2D(_Corteza); SAMPLER(sampler_Corteza);
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor, _ColorCorteza;
            half _Corte;
        CBUFFER_END

        Variantes Vert(Atributos v)
        {
            Variantes o = (Variantes)0;
            UNITY_SETUP_INSTANCE_ID(v);
            UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
            float3 pie = PieDelArbol();
            o.posicionWS = Viento(TransformObjectToWorld(v.posicion.xyz), pie, v.color.g);
            o.posicionCS = TransformWorldToHClip(o.posicionWS);
            o.normalWS = TransformObjectToWorldNormal(v.normal);
            o.uv = v.uv;
            o.tinte = TinteDelArbol(pie) * v.color.r * (0.8 + 0.4 * v.color.b);
            o.nieblaFundido = half2(ComputeFogFactor(o.posicionCS.z), Fundido(pie));
            return o;
        }

        // El color, y de paso recorta lo que no es arbol
        half3 ColorArbol(Variantes i)
        {
            Punteado(i.posicionCS, i.nieblaFundido.y, false);
            float2 dx = ddx(i.uv), dy = ddy(i.uv);
            half4 c;
            UNITY_BRANCH if (i.uv.x > 1.5)
                c = half4(SAMPLE_TEXTURE2D_GRAD(_Corteza, sampler_Corteza, i.uv, dx, dy).rgb * _ColorCorteza.rgb, 1);
            else
            {
                c = SAMPLE_TEXTURE2D_GRAD(_BaseMap, sampler_BaseMap, i.uv, dx, dy);
                clip(c.a - _Corte);
                c.rgb *= _BaseColor.rgb;
            }
            return c.rgb * i.tinte;
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _FORWARD_PLUS
            #pragma multi_compile_fog
            half4 Frag(Variantes i) : SV_Target { return IluminarArbol(i, ColorArbol(i)); }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            half Frag(Variantes i) : SV_Target { ColorArbol(i); return i.posicionCS.z; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            half4 Frag(Variantes i) : SV_Target { ColorArbol(i); return half4(NormalizeNormalPerPixel(i.normalWS), 0); }
            ENDHLSL
        }
        // Solo color, sin luz: con esto el editor hace la foto para el arbol de lejos
        Pass
        {
            Name "Foto"
            Tags { "LightMode" = "Foto" }
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex VertFoto
            #pragma fragment FragFoto
            Variantes VertFoto(Atributos v)
            {
                Variantes o = (Variantes)0;
                o.posicionCS = TransformObjectToHClip(v.posicion.xyz);
                o.uv = v.uv;
                o.tinte = v.color.r * (0.8 + 0.4 * v.color.b);
                return o;
            }
            half4 FragFoto(Variantes i) : SV_Target
            {
                i.nieblaFundido.y = 0;
                return half4(ColorArbol(i), 1);
            }
            ENDHLSL
        }
    }
}
