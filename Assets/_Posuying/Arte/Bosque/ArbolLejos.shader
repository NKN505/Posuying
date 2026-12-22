// Arbol de lejos: dos triangulos con su foto, girados hacia la camara (ver ArbolComun.hlsl).
// La matriz no es una normal: columna 0 = giro del arbol x ancho, columna 1 = arriba x alto,
// columna 2 = fondo x (numero de arbol + 1). Asi todos los de lejos van en una llamada.
Shader "Posuying/Arbol Lejos"
{
    Properties
    {
        [MainTexture] _BaseMap ("Fotos", 2D) = "white" {}
        [MainColor] _BaseColor ("Tinte", Color) = (1,1,1,1)
        _Rejilla ("Columnas y filas", Vector) = (8,4,0,0)
        _Corte ("Recorte", Range(0,1)) = 0.4
    }
    SubShader
    {
        Tags { "RenderType"="TransparentCutout" "RenderPipeline"="UniversalPipeline" "Queue"="AlphaTest" }
        Cull Off

        HLSLINCLUDE
        #include "ArbolComun.hlsl"
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST, _Rejilla;
            half4 _BaseColor;
            half _Corte;
        CBUFFER_END

        Variantes Vert(Atributos v)
        {
            Variantes o = (Variantes)0;
            UNITY_SETUP_INSTANCE_ID(v);
            UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
            float4x4 m = UNITY_MATRIX_M;
            float3 pie = PieDelArbol();
            float3 ejeX = float3(m._m00, m._m10, m._m20), ejeY = float3(m._m01, m._m11, m._m21), ejeZ = float3(m._m02, m._m12, m._m22);
            float ancho = length(ejeX), n = length(ejeZ);
            float3 aCamara = _WorldSpaceCameraPos - pie;
            aCamara.y = 0;
            aCamara = normalize(aCamara + float3(1e-4, 0, 0));
            // De las dos fotos (de frente y de lado), la mas parecida; por detras, en espejo
            float porX = dot(aCamara, ejeX) / ancho, porZ = dot(aCamara, ejeZ) / n;
            bool lado = abs(porX) > abs(porZ);
            float espejo = (lado ? porX : porZ) < 0 ? -1 : 1;

            float3 derecha = normalize(cross(ejeY, aCamara));
            float x = v.posicion.x;                       // -0.5 a 0.5
            o.posicionWS = Viento(pie + derecha * x * ancho + ejeY * v.posicion.y, pie, 0);
            o.posicionCS = TransformWorldToHClip(o.posicionWS);
            o.normalWS = normalize(derecha * x * 1.6 + aCamara * 0.6 + float3(0, 0.6, 0));

            float foto = (round(n) - 1) * 2 + (lado ? 1 : 0);
            float2 celda = float2(fmod(foto, _Rejilla.x), floor(foto / _Rejilla.x + 0.001));
            o.uv = (celda + float2(x * espejo + 0.5, v.posicion.y)) / _Rejilla.xy;
            o.tinte = TinteDelArbol(pie) * _BaseColor.rgb;
            o.nieblaFundido = half2(ComputeFogFactor(o.posicionCS.z), Fundido(pie));
            return o;
        }

        half3 ColorArbol(Variantes i)
        {
            half4 c = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv);
            clip(c.a - _Corte);
            Punteado(i.posicionCS, i.nieblaFundido.y, true);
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
    }
}
