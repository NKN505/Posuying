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

// Lo que refleja el agua del suelo (lo pone Mojar)
static half3 _Reflejo = 0;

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
    s.emission = _Reflejo;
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

// ---- Aspecto provisional: noche humeda (AspectoVisual.cs) ----
// Con los valores globales a cero no hace nada.

TEXTURE2D(_AspectoLluvia);   // altura de lo primero que toca la lluvia
TEXTURE2D(_AspectoRuido);    // R manchas anchas, G detalle; repartidos por igual de 0 a 1
float4 _AspectoZona;         // esquina x, z y 1/tamano x, z
half4 _AspectoA;             // humedad, umbral de charcos, suciedad, chorretones
half4 _AspectoB;             // x: 1 = detalle completo (PC)

float AlturaLluvia(float2 xz)
{
    float2 uv = (xz - _AspectoZona.xy) * _AspectoZona.zw;
    // Fuera de lo medido no hay edificios: todo a cielo abierto
    if (any(uv < 0) || any(uv > 1)) return -200;
    return SAMPLE_TEXTURE2D_LOD(_AspectoLluvia, sampler_LinearClamp, uv, 0).r;
}

// absorbe: 1 = apenas brilla al mojarse (hierba). encharca: cuanto se encharca en llano
void Mojar(float3 pos, half3 nGeo, half absorbe, half encharca, inout half3 color, inout half3 normal, inout half brillo)
{
    UNITY_BRANCH if (_AspectoA.x + _AspectoA.z + _AspectoA.w <= 0) return;

    half arriba = saturate(nGeo.y);
    half cielo = smoothstep(-1.2, -0.25, pos.y - AlturaLluvia(pos.xz + nGeo.xz * 0.6));
    half2 ruido = SAMPLE_TEXTURE2D(_AspectoRuido, sampler_LinearRepeat, pos.xz * 0.045).rg;

    // Paredes: pie sucio y chorretones
    UNITY_BRANCH if (abs(nGeo.y) < 0.5)
    {
        float alto = pos.y - AlturaLluvia(pos.xz + normalize(nGeo.xz) * 1.3);
        half pie = saturate(1 - alto / (0.5 + 1.3 * ruido.g)) * step(-0.4, alto);
        color *= lerp(1, half3(0.42, 0.38, 0.33), pie * _AspectoA.z);
        UNITY_BRANCH if (_AspectoB.x > 0 && cielo > 0.01)
        {
            float largo = abs(nGeo.x) > abs(nGeo.z) ? pos.z : pos.x;
            half c = SAMPLE_TEXTURE2D(_AspectoRuido, sampler_LinearRepeat, float2(largo * 0.3, pos.y * 0.018)).g;
            // Nacen arriba del muro y se pierden al bajar, unos antes que otros
            float bajo = AlturaLluvia(pos.xz - normalize(nGeo.xz) * 0.4) - pos.y;
            half cae = 1 - saturate(bajo / (0.8 + 3.5 * c));
            color *= 1 - 0.4 * smoothstep(0.35, 1, c) * cae * lerp(0.4, 1, ruido.r) * cielo * _AspectoA.w;
        }
    }

    half mojado = cielo * _AspectoA.x * lerp(0.35, 1, arriba) * lerp(0.6, 1, ruido.g);
    color *= 1 - 0.25 * mojado;
    brillo = lerp(brillo, max(brillo, lerp(0.62, 0.3, absorbe)), mojado);

    half charco = cielo * encharca * smoothstep(0.96, 0.99, nGeo.y) * smoothstep(_AspectoA.y - 0.03, _AspectoA.y + 0.05, ruido.r) * step(0.001, _AspectoA.x);
    color *= 1 - 0.45 * charco;
    normal = normalize(lerp(normal, half3(0, 1, 0), charco * 0.95));
    brillo = lerp(brillo, 0.9, charco);

    // El cielo que se refleja es la bruma. Como en el agua de verdad, casi nada
    // mirando a los pies y mucho a lo lejos
    half rasante = 1 - saturate(dot(normal, GetWorldSpaceNormalizeViewDir(pos)));
    half agua = max(charco, 0.18 * mojado * arriba * (1 - absorbe));
    _Reflejo = unity_FogColor.rgb * (agua * 2.4 * (0.04 + 0.96 * pow(rasante, 4)));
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
