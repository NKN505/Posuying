// La bruma volumetrica (la maneja Scripts/Entorno/BrumaVolumen.cs). Cuatro pases:
//
//   0 Distancia   a cuanto esta cada pixel, a media resolucion
//   1 Aire        recorre a trozos el aire que hay entre la camara y cada pixel: cuanta
//                 bruma hay ahi (con bancos que se mueven), cuanta luz le llega (luna,
//                 linternas, faroles, con sus sombras) y cuanto tapa lo de detras
//   2 Suavizar    quita el grano sin mezclar cosas que estan a distinta distancia
//   3 Componer    lo pone sobre la imagen, a tamano completo, con el cielo al fondo
//
// Las sombras y el recorrido por las luces siguen la idea de "URP Volumetric Light", de
// Cristian Qiu (licencia MIT), el paquete que se uso hasta diciembre de 2026.
Shader "Hidden/Posuying/BrumaVolumen"
{
    HLSLINCLUDE
    #pragma target 3.5
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
    #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Random.hlsl"

    TEXTURE2D_FLOAT(_BrumaFondo);       // profundidad de la camara
    TEXTURE2D_FLOAT(_BrumaDistancia);   // metros, a media resolucion
    TEXTURE2D(_BrumaAire);              // rgb: luz que manda la bruma; a: cuanto deja ver

    float4 _BrumaTamano;    // xy: pixeles a media resolucion; zw: a tamano completo
    float4 _Bruma;          // x: lo que tapa cada metro de cerca; y: lo que crece con la distancia; z: hasta donde se calcula; w: fotograma
    float4 _BrumaColor;
    float4 _BrumaCielo;     // rgb: cielo de noche; a: brillo de la luna

    struct Pixel { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };

    Pixel Pantalla(uint id : SV_VertexID)
    {
        Pixel o;
        o.pos = GetFullScreenTriangleVertexPosition(id);
        o.uv = GetFullScreenTriangleTexCoord(id);
        return o;
    }

    // Direccion en la que mira un pixel, y lo que alarga la distancia no mirar al centro
    float3 Direccion(float2 uv, out float alargue)
    {
        float3 d = normalize(ComputeWorldSpacePosition(uv, UNITY_RAW_FAR_CLIP_VALUE, UNITY_MATRIX_I_VP) - _WorldSpaceCameraPos);
        alargue = 1.0 / max(0.05, dot(d, -UNITY_MATRIX_V[2].xyz));
        return d;
    }
    ENDHLSL

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        ZTest Always ZWrite Off Cull Off

        Pass
        {
            Name "Distancia"
            HLSLPROGRAM
            #pragma vertex Pantalla
            #pragma fragment Frag

            // De cada cuatro pixeles, el mas cercano o el mas lejano, alternando como en un
            // tablero: asi en los bordes quedan muestras de los dos lados
            float Frag(Pixel i) : SV_Target
            {
                int2 p = int2(i.pos.xy) * 2, tope = int2(_BrumaTamano.zw) - 1;
                float a = LOAD_TEXTURE2D(_BrumaFondo, min(p, tope)).r;
                float b = LOAD_TEXTURE2D(_BrumaFondo, min(p + int2(1, 0), tope)).r;
                float c = LOAD_TEXTURE2D(_BrumaFondo, min(p + int2(0, 1), tope)).r;
                float d = LOAD_TEXTURE2D(_BrumaFondo, min(p + int2(1, 1), tope)).r;
                bool par = ((int(i.pos.x) + int(i.pos.y)) & 1) == 0;
                return LinearEyeDepth(par ? max(max(a, b), max(c, d)) : min(min(a, b), min(c, d)), _ZBufferParams);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Aire"
            HLSLPROGRAM
            #pragma vertex Pantalla
            #pragma fragment Frag
            #pragma multi_compile _ _FORWARD_PLUS
            #pragma multi_compile_fragment _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_local_fragment _ _JIRONES

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/VolumeRendering.hlsl"

            TEXTURE3D(_BrumaRuido); SAMPLER(sampler_BrumaRuido);
            TEXTURE2D(_AspectoLluvia);      // altura de lo primero que hay mirando desde el cielo (AspectoVisual)
            float4 _AspectoZona;

            float _BrumaPasos;
            uint _BrumaCuantasLuces;
            float4 _BrumaAltura;    // x: suelo; y: 1 / metros en que se aclara hacia arriba; z: capa a ras de suelo; w: 1 / su grosor
            float4 _BrumaBancos;    // x: 1 / tamano; y: 1 / tamano de los jirones; z: contraste; w: peso de los jirones
            float4 _BrumaViento, _BrumaViento2;
            float4 _BrumaLuna;      // x: brillo; y: cuanto se concentra hacia la luna; z: relieve
            float4 _BrumaDentro;    // x: bruma bajo techo; y: luz bajo techo; z: hay mapa de alturas
            float4 _BrumaFocos;     // x: cuanto se concentra; y: lo que se gasta la luz por metro
            float _BrumaLuces[MAX_VISIBLE_LIGHTS];      // brillo en el aire de cada luz
            float _BrumaRadios[MAX_VISIBLE_LIGHTS];     // pegado a la luz no brilla: quemaria la pantalla

            // Cuanta bruma hay en un punto: 1 es lo normal
            float Espesor(float3 p, float lod, out float banco, out float dentro)
            {
                // Bancos anchos y tumbados, y jirones pequenos que van mas deprisa
                float3 q = float3(p.x, p.y * 2.2, p.z);
                banco = SAMPLE_TEXTURE3D_LOD(_BrumaRuido, sampler_BrumaRuido, q * _BrumaBancos.x + _BrumaViento.xyz, lod).r;
                #if _JIRONES
                banco = lerp(banco, SAMPLE_TEXTURE3D_LOD(_BrumaRuido, sampler_BrumaRuido, q * _BrumaBancos.y + _BrumaViento2.xyz, lod).g, _BrumaBancos.w);
                #endif

                float alto = p.y - _BrumaAltura.x;
                float capa = exp(-max(0.0, alto) * _BrumaAltura.y);
                dentro = 0.0;
                if (_BrumaDentro.z > 0.0)
                {
                    float techo = SAMPLE_TEXTURE2D_LOD(_AspectoLluvia, sampler_LinearClamp, (p.xz - _AspectoZona.xy) * _AspectoZona.zw, 0).r;
                    dentro = smoothstep(0.5, 2.2, techo - p.y);
                    if (techo < _BrumaAltura.x + 3.0) alto = p.y - techo;     // sigue el terreno; en los tejados no se posa
                }
                float ras = _BrumaAltura.z * exp(-max(0.0, alto) * _BrumaAltura.w) * smoothstep(0.3, 0.85, banco);
                float mancha = lerp(1.0 - _BrumaBancos.z, 1.0 + _BrumaBancos.z, smoothstep(0.15, 0.85, banco));
                return (mancha * capa + ras) * lerp(1.0, _BrumaDentro.x, dentro);
            }

            float SombraLuna(float3 p)
            {
                #if defined(MAIN_LIGHT_CALCULATE_SHADOWS)
                float4 c = TransformWorldToShadowCoord(p);
                if (c.z <= 0.0 || c.z >= 1.0) return 1.0;
                return LerpWhiteTo(SAMPLE_TEXTURE2D_SHADOW(_MainLightShadowmapTexture, sampler_LinearClampCompare, c.xyz), _MainLightShadowParams.x);
                #else
                return 1.0;
                #endif
            }

            float SombraLuz(int luz, float3 p, float3 haciaLuz)
            {
                #if defined(ADDITIONAL_LIGHT_CALCULATE_SHADOWS)
                half4 datos = GetAdditionalLightShadowParams(luz);
                int cara = datos.w;
                if (cara < 0) return 1.0;
                if (datos.z) cara += CubeMapFaceID(-haciaLuz);
                #if USE_STRUCTURED_BUFFER_FOR_LIGHT_DATA
                float4 c = mul(_AdditionalLightsWorldToShadow_SSBO[cara], float4(p, 1.0));
                #else
                float4 c = mul(_AdditionalLightsWorldToShadow[cara], float4(p, 1.0));
                #endif
                c.xyz /= max(0.00001, c.w);
                if (c.z <= 0.0 || c.z >= 1.0) return 1.0;
                return LerpWhiteTo(SAMPLE_TEXTURE2D_SHADOW(_AdditionalLightsShadowmapTexture, sampler_LinearClampCompare, c.xyz), datos.x);
                #else
                return 1.0;
                #endif
            }

            // Mirando hacia una luz, la bruma brilla mas que de espaldas a ella (1 = igual por todos lados)
            float Hacia(float concentracion, float coseno)
            {
                return lerp(1.0, 4.0 * PI * CornetteShanksPhaseFunction(concentracion, coseno), 0.8);
            }

            float3 Luces(float2 uv, float3 p, float3 dir)
            {
                float3 suma = 0.0;
                InputData inputData = (InputData)0;     // lo que mira el bucle de luces de Forward+
                inputData.normalizedScreenSpaceUV = uv;
                inputData.positionWS = p;
                LIGHT_LOOP_BEGIN(_BrumaCuantasLuces)
                    float brillo = _BrumaLuces[lightIndex];
                    UNITY_BRANCH
                    if (brillo > 0.0)
                    {
                        Light luz = GetAdditionalPerObjectLight(lightIndex, p);
                        #if USE_STRUCTURED_BUFFER_FOR_LIGHT_DATA
                        float3 hasta = _AdditionalLightsBuffer[lightIndex].position.xyz - p;
                        #else
                        float3 hasta = _AdditionalLightsPosition[lightIndex].xyz - p;
                        #endif
                        float d = length(hasta);
                        UNITY_BRANCH
                        if (luz.distanceAttenuation > 0.0001)
                            suma += luz.color * (brillo * luz.distanceAttenuation * SombraLuz(lightIndex, p, luz.direction) *
                                Hacia(_BrumaFocos.x, dot(dir, luz.direction)) * smoothstep(0.0, _BrumaRadios[lightIndex], d) * exp(-d * _BrumaFocos.y));
                    }
                LIGHT_LOOP_END
                return suma;
            }

            float4 Frag(Pixel i) : SV_Target
            {
                float alargue;
                float3 dir = Direccion(i.uv, alargue);
                float hasta = min(LOAD_TEXTURE2D(_BrumaDistancia, int2(i.pos.xy)).r * alargue, _Bruma.z);
                float azar = InterleavedGradientNoise(i.pos.xy, int(_Bruma.w));

                float3 haciaLuna = _MainLightPosition.xyz;
                float3 luna = _MainLightColor.rgb * (_BrumaLuna.x * Hacia(_BrumaLuna.y, dot(dir, haciaLuna)));

                float3 luz = 0.0, fuente = 0.0;
                float deja = 1.0, t0 = 0.0;
                UNITY_LOOP
                for (float k = 1.0; k <= _BrumaPasos; k += 1.0)
                {
                    if (t0 >= hasta) break;
                    // Trozos cortos cerca, donde se nota, y largos a lo lejos
                    float x = k / _BrumaPasos;
                    float t1 = min(_Bruma.z * x * (0.35 + 0.65 * x), hasta);
                    float tramo = t1 - t0, s = t0 + tramo * azar;
                    float3 p = _WorldSpaceCameraPos + dir * s;
                    float lod = max(0.0, log2(tramo * 64.0 * _BrumaBancos.x));

                    float banco, dentro;
                    float espesor = Espesor(p, lod, banco, dentro);

                    // Relieve: un banco esta mas claro por el lado de la luna
                    float relieve = 1.0;
                    #if _JIRONES
                    float3 q = p + haciaLuna * 2.5;
                    relieve += _BrumaLuna.z * (banco - SAMPLE_TEXTURE3D_LOD(_BrumaRuido, sampler_BrumaRuido,
                        float3(q.x, q.y * 2.2, q.z) * _BrumaBancos.x + _BrumaViento.xyz, lod).r);
                    #endif
                    fuente = _BrumaColor.rgb * (relieve * lerp(1.0, _BrumaDentro.y, dentro)) + luna * (SombraLuna(p) * relieve);

                    float pasa = exp(-espesor * (_Bruma.x + _Bruma.y * s) * tramo);
                    luz += deja * ((1.0 - pasa) * fuente + Luces(i.uv, p, dir) * (espesor * tramo * sqrt(pasa)));
                    deja *= pasa;
                    t0 = t1;
                    if (deja < 0.015) { luz += deja * fuente; deja = 0.0; break; }
                }
                return float4(luz, deja);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Suavizar"
            HLSLPROGRAM
            #pragma vertex Pantalla
            #pragma fragment Frag

            float4 _BrumaPaso;      // xy: hacia donde

            float4 Frag(Pixel i) : SV_Target
            {
                static const float Peso[4] = { 0.2707, 0.2167, 0.1112, 0.0366 };
                int2 p = int2(i.pos.xy), tope = int2(_BrumaTamano.xy) - 1;
                float z = LOAD_TEXTURE2D(_BrumaDistancia, p).r;
                float4 suma = LOAD_TEXTURE2D(_BrumaAire, p) * Peso[0];
                float total = Peso[0];
                UNITY_UNROLL
                for (int k = -3; k <= 3; k++)
                {
                    if (k == 0) continue;
                    int2 q = clamp(p + k * int2(_BrumaPaso.xy), 0, tope);
                    float salto = (LOAD_TEXTURE2D(_BrumaDistancia, q).r - z) / (0.08 * z + 0.1);
                    float w = Peso[abs(k)] * exp(-salto * salto);
                    suma += LOAD_TEXTURE2D(_BrumaAire, q) * w;
                    total += w;
                }
                return suma / total;
            }
            ENDHLSL
        }

        Pass
        {
            Name "Componer"
            Blend One SrcAlpha
            ColorMask RGB
            HLSLPROGRAM
            #pragma vertex Pantalla
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            // El cielo que asoma donde la bruma es mas fina: noche y la luna, deshecha por la bruma
            float3 Cielo(float3 dir)
            {
                float3 haciaLuna = _MainLightPosition.xyz;
                float m = saturate(dot(dir, haciaLuna));
                float luna = 0.35 * pow(m, 1800.0) + 0.16 * pow(m, 220.0) + 0.05 * pow(m, 24.0);
                UNITY_BRANCH
                if (m > 0.9995)
                {
                    // El disco, con los bordes blandos y sus manchas
                    float3 lado = normalize(cross(float3(0.0, 1.0, 0.001), haciaLuna));
                    float2 q = float2(dot(dir, lado), dot(dir, cross(haciaLuna, lado))) / 0.0225;
                    float2 a = q - float2(-0.35, 0.25), b = q - float2(0.15, 0.40), c = q - float2(0.32, -0.08), d = q - float2(-0.12, -0.35);
                    float manchas = 0.34 * exp(-dot(a, a) * 7.0) + 0.28 * exp(-dot(b, b) * 9.0) + 0.24 * exp(-dot(c, c) * 10.0) + 0.16 * exp(-dot(d, d) * 12.0);
                    luna += smoothstep(0.99964, 0.99982, m) * (1.0 - manchas);
                }
                return _BrumaCielo.rgb * lerp(1.25, 0.7, saturate(dir.y * 1.4)) + _MainLightColor.rgb * (luna * _BrumaCielo.a);
            }

            float4 Frag(Pixel i) : SV_Target
            {
                int2 p = int2(i.pos.xy);
                float z = LinearEyeDepth(LOAD_TEXTURE2D(_BrumaFondo, p).r, _ZBufferParams);

                // De los cuatro vecinos a media resolucion pesan mas los que estan a la misma distancia
                float2 q = i.pos.xy * 0.5 - 0.5;
                int2 base = int2(floor(q)), tope = int2(_BrumaTamano.xy) - 1;
                float2 f = q - base;
                float4 aire = 0.0;
                float total = 0.0;
                UNITY_UNROLL
                for (int k = 0; k < 4; k++)
                {
                    int2 o = int2(k & 1, k >> 1), v = clamp(base + o, 0, tope);
                    float salto = abs(LOAD_TEXTURE2D(_BrumaDistancia, v).r - z) / z;
                    float w = (o.x ? f.x : 1.0 - f.x) * (o.y ? f.y : 1.0 - f.y) + 0.001;
                    w /= 0.0004 + salto * salto;
                    aire += LOAD_TEXTURE2D(_BrumaAire, v) * w;
                    total += w;
                }
                aire /= total;

                // Al final del alcance todo se deshace en el cielo: nada aparece ni desaparece de golpe
                float alargue;
                float3 dir = Direccion(i.uv, alargue);
                float lejos = smoothstep(0.70, 0.98, z * alargue / _Bruma.z);
                UNITY_BRANCH
                if (lejos > 0.0) { aire.rgb += aire.a * lejos * Cielo(dir); aire.a *= 1.0 - lejos; }

                // Un poco de grano para que los tonos oscuros no salgan a franjas
                aire.rgb *= 1.0 + (InterleavedGradientNoise(i.pos.xy, int(_Bruma.w)) - 0.5) * 0.05;
                return aire;
            }
            ENDHLSL
        }
    }
    Fallback Off
}
