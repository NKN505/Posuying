// Borde de luz de luna sobre enemigos, jugadores, armas y objetos (AspectoPersonajes.cs).
// Se pinta encima de lo que ya hay, sumando, sin tocar los materiales de cada modelo.
Shader "Hidden/Posuying/BordeLuz"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Name "BordeLuz"
            Blend One One
            ZWrite Off
            ZTest Equal
            Cull Back

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "Assets/_Posuying/Arte/Arcade/Shaders/ArcadeComun.hlsl"

            half4 _BordeColor;      // rgb: luz ya multiplicada por la fuerza; a: finura del borde
            float4 _BordeLejos;     // x: donde empieza a apagarse, y: donde ya no hay

            struct Entrada
            {
                float4 posicion : POSITION;
                float3 normal   : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Variantes Vert(Entrada v)
            {
                Variantes o = (Variantes)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.posicionWS = TransformObjectToWorld(v.posicion.xyz);
                o.posicionCS = TransformWorldToHClip(o.posicionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normal);
                o.niebla = ComputeFogFactor(o.posicionCS.z);
                return o;
            }

            half4 Frag(Variantes i) : SV_Target
            {
                float3 haciaCamara = _WorldSpaceCameraPos - i.posicionWS;
                float lejos = length(haciaCamara);
                half3 n = normalize(i.normalWS);
                half borde = pow(1 - saturate(dot(n, haciaCamara / max(lejos, 1e-3))), _BordeColor.a);

                // Mas por el lado de la luna y por arriba; nada bajo techo ni a lo lejos,
                // para no delatar a los enemigos que estan a oscuras
                borde *= 0.3 + 0.7 * saturate(dot(n, _MainLightPosition.xyz));
                borde *= saturate(0.65 + 0.5 * n.y);
                borde *= smoothstep(-1.2, -0.25, i.posicionWS.y - AlturaLluvia(i.posicionWS.xz));
                borde *= 1 - smoothstep(_BordeLejos.x, _BordeLejos.y, lejos);
                borde *= lerp(0.3, 1, smoothstep(0.6, 1.8, lejos));     // las armas en la mano, menos
                return half4(_BordeColor.rgb * borde * ComputeFogIntensity(i.niebla), 0);
            }
            ENDHLSL
        }
    }
}
