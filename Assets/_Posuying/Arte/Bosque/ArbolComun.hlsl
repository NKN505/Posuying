#ifndef POSUYING_ARBOL_COMUN
#define POSUYING_ARBOL_COMUN

// Arboles del bosque (los dibuja Bosque.cs en bloque). De cerca, la malla con ramas; de
// lejos, una foto del mismo arbol que mira a la camara. En la franja de _ArbolFundido
// (x = empieza, y = acaba) se mezclan punteados, y asi no se ve el cambio.

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

float4 _ArbolFundido;

struct Atributos
{
    float4 posicion : POSITION;
    float3 normal   : NORMAL;
    float2 uv       : TEXCOORD0;
    half4  color    : COLOR;        // r = sombra propia, g = cuanto lo mueve el viento, b = tono de la rama
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

struct Variantes
{
    float4 posicionCS : SV_POSITION;
    float3 posicionWS : TEXCOORD0;
    half3  normalWS   : TEXCOORD1;
    float2 uv         : TEXCOORD2;
    half3  tinte      : TEXCOORD3;
    half2  nieblaFundido : TEXCOORD4;
    UNITY_VERTEX_OUTPUT_STEREO
};

float3 PieDelArbol() { return float3(UNITY_MATRIX_M._m03, UNITY_MATRIX_M._m13, UNITY_MATRIX_M._m23); }

// 0 = de cerca, 1 = de lejos. Por arbol, no por pixel
half Fundido(float3 pie)
{
    float d = distance(pie.xz, _WorldSpaceCameraPos.xz);
    return saturate((d - _ArbolFundido.x) / max(0.01, _ArbolFundido.y - _ArbolFundido.x));
}

// Cada arbol con su verde: unos mas claros, otros tirando a pardo
half3 TinteDelArbol(float3 pie)
{
    float2 h = frac(sin(float2(dot(pie.xz, float2(12.99, 78.23)), dot(pie.xz, float2(39.35, 11.14)))) * 43758.55);
    return lerp(half3(0.72, 0.8, 0.8), half3(1.25, 1.15, 0.95), h.x) * lerp(half3(1, 1, 1), half3(1.2, 0.95, 0.75), h.y * h.y);
}

float3 Viento(float3 ws, float3 pie, half cuanto)
{
    float fase = dot(pie.xz, float2(0.13, 0.17));
    float alto = max(0, ws.y - pie.y);
    float tronco = sin(_Time.y * 0.9 + fase) * 0.0009 * alto * alto;
    float rama = sin(_Time.y * 2.1 + fase * 7 + dot(ws, float3(0.9, 0.7, 0.8))) * 0.05 * cuanto;
    return ws + float3(tronco + rama, rama * 0.6, tronco * 0.5);
}

void Punteado(float4 posicionCS, half fundido, bool lejos)
{
    half r = InterleavedGradientNoise(posicionCS.xy, 0);
    clip(lejos ? fundido - r - 0.001 : r - fundido);
}

half4 IluminarArbol(Variantes i, half3 color)
{
    InputData d = (InputData)0;
    d.positionWS = i.posicionWS;
    d.positionCS = i.posicionCS;
    d.normalWS = normalize(i.normalWS);
    d.viewDirectionWS = GetWorldSpaceNormalizeViewDir(i.posicionWS);
    d.fogCoord = i.nieblaFundido.x;
    d.bakedGI = SampleSH(d.normalWS);
    d.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.posicionCS);
    d.shadowMask = half4(1, 1, 1, 1);

    SurfaceData s = (SurfaceData)0;
    s.albedo = color;
    s.occlusion = 1;
    s.alpha = 1;
    s.normalTS = half3(0, 0, 1);

    half4 c = UniversalFragmentBlinnPhong(d, s);
    return half4(MixFog(c.rgb, i.nieblaFundido.x), 1);
}
#endif
