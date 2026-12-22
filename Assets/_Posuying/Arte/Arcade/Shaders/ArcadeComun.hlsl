#ifndef POSUYING_ARCADE_COMUN
#define POSUYING_ARCADE_COMUN

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

struct Atributos
{
    float4 posicion : POSITION;
    float3 normal   : NORMAL;
    half4  color    : COLOR;
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

struct Variantes
{
    float4 posicionCS : SV_POSITION;
    float3 posicionWS : TEXCOORD0;
    half3  normalWS   : TEXCOORD1;
    half4  color      : TEXCOORD2;
    half   niebla     : TEXCOORD3;
    UNITY_VERTEX_OUTPUT_STEREO
};

Variantes VertLuz(Atributos v)
{
    Variantes o = (Variantes)0;
    UNITY_SETUP_INSTANCE_ID(v);
    UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
    o.posicionWS = TransformObjectToWorld(v.posicion.xyz);
    o.posicionCS = TransformWorldToHClip(o.posicionWS);
    o.normalWS = TransformObjectToWorldNormal(v.normal);
    o.color = v.color;
    o.niebla = ComputeFogFactor(o.posicionCS.z);
    return o;
}

// Iluminacion normal de URP con el color, la normal y el brillo que calcule cada shader
half4 Iluminar(Variantes i, half3 color, half3 normalWS, half brillo, half metal)
{
    InputData d = (InputData)0;
    d.positionWS = i.posicionWS;
    d.positionCS = i.posicionCS;
    d.normalWS = normalWS;
    d.viewDirectionWS = GetWorldSpaceNormalizeViewDir(i.posicionWS);
    #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
        d.shadowCoord = ComputeScreenPos(TransformWorldToHClip(i.posicionWS));
    #else
        d.shadowCoord = TransformWorldToShadowCoord(i.posicionWS);
    #endif
    d.fogCoord = i.niebla;
    d.bakedGI = SampleSH(normalWS);
    d.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.posicionCS);
    d.shadowMask = half4(1, 1, 1, 1);

    SurfaceData s = (SurfaceData)0;
    s.albedo = color;
    s.metallic = metal;
    s.smoothness = brillo;
    s.occlusion = 1;
    s.alpha = 1;
    s.normalTS = half3(0, 0, 1);

    half4 c = UniversalFragmentPBR(d, s);
    c.rgb = MixFog(c.rgb, i.niebla);
    return half4(c.rgb, 1);
}

// ---- Proyeccion desde el mundo: los modelos no tienen UV ----

half3 PesosTriplanar(half3 n)
{
    half3 p = pow(abs(n), 6);
    return p / max(p.x + p.y + p.z, 1e-4);
}

void Triplanar(TEXTURE2D_PARAM(mapa, sm), TEXTURE2D_PARAM(normales, sn), float3 pos, half3 n, half fuerza,
               out half3 color, out half3 normalWS)
{
    half3 p = PesosTriplanar(n);
    float3 dx = ddx(pos), dy = ddy(pos);
    color = 0;
    half3 suma = 0;

    // Solo las caras que cuentan: en una pared recta es una lectura y no tres
    UNITY_BRANCH if (p.x > 0.02)
    {
        color += p.x * SAMPLE_TEXTURE2D_GRAD(mapa, sm, pos.zy, dx.zy, dy.zy).rgb;
        half3 t = UnpackNormalScale(SAMPLE_TEXTURE2D_GRAD(normales, sn, pos.zy, dx.zy, dy.zy), fuerza);
        suma += p.x * half3(n.x, n.y + t.y, n.z + t.x);
    }
    UNITY_BRANCH if (p.y > 0.02)
    {
        color += p.y * SAMPLE_TEXTURE2D_GRAD(mapa, sm, pos.xz, dx.xz, dy.xz).rgb;
        half3 t = UnpackNormalScale(SAMPLE_TEXTURE2D_GRAD(normales, sn, pos.xz, dx.xz, dy.xz), fuerza);
        suma += p.y * half3(n.x + t.x, n.y, n.z + t.y);
    }
    UNITY_BRANCH if (p.z > 0.02)
    {
        color += p.z * SAMPLE_TEXTURE2D_GRAD(mapa, sm, pos.xy, dx.xy, dy.xy).rgb;
        half3 t = UnpackNormalScale(SAMPLE_TEXTURE2D_GRAD(normales, sn, pos.xy, dx.xy, dy.xy), fuerza);
        suma += p.z * half3(n.x + t.x, n.y + t.y, n.z);
    }
    normalWS = normalize(suma);
}

// ---- Pases de sombra y profundidad ----

float3 _LightDirection;
float3 _LightPosition;

float4 VertSombra(Atributos v) : SV_POSITION
{
    float3 ws = TransformObjectToWorld(v.posicion.xyz);
    float3 n = TransformObjectToWorldNormal(v.normal);
    #if _CASTING_PUNCTUAL_LIGHT_SHADOW
        float3 l = normalize(_LightPosition - ws);
    #else
        float3 l = _LightDirection;
    #endif
    float4 cs = TransformWorldToHClip(ApplyShadowBias(ws, n, l));
    return ApplyShadowClamping(cs);
}
half4 FragNada() : SV_Target { return 0; }

half4 FragNormales(Variantes i) : SV_Target
{
    return half4(NormalizeNormalPerPixel(i.normalWS), 0);
}
half FragProfundidad(Variantes i) : SV_Target { return i.posicionCS.z; }

#endif
