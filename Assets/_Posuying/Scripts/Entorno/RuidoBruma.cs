using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Experimental.Rendering;

// La forma de los bancos de bruma: un cubo de ruido que se repite sin costuras en las
// tres direcciones. R: manchas anchas; G: jirones finos. Se calcula al arrancar (unas
// centesimas de segundo), asi no hace falta guardar otro archivo en el proyecto.
//
// Los valores van repartidos por igual entre 0 y 1: la media es siempre 0.5 y cambiar
// el contraste de los bancos no espesa ni aclara la bruma en conjunto.
public static class RuidoBruma
{
    public const int Lado = 64;

    public static Texture3D Crear()
    {
        int n = Lado * Lado * Lado;
        var valores = new NativeArray<float2>(n, Allocator.TempJob);
        var bytes = new NativeArray<byte>(n * 2, Allocator.Temp);
        try
        {
            new Trabajo { salida = valores }.Schedule(n, 1024).Complete();
            Repartir(valores, bytes, 0);
            Repartir(valores, bytes, 1);
            var t = new Texture3D(Lado, Lado, Lado, GraphicsFormat.R8G8_UNorm, TextureCreationFlags.MipChain)
                { name = "Ruido de bruma", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear };
            t.SetPixelData(bytes, 0);
            t.Apply(true, true);
            return t;
        }
        finally { valores.Dispose(); bytes.Dispose(); }
    }

    // De cada valor, que parte de los demas queda por debajo
    private static void Repartir(NativeArray<float2> valores, NativeArray<byte> bytes, int canal)
    {
        const int cajas = 2048;
        float min = float.MaxValue, max = float.MinValue;
        for (int i = 0; i < valores.Length; i++) { float v = valores[i][canal]; min = math.min(min, v); max = math.max(max, v); }
        float escala = (cajas - 1) / math.max(1e-6f, max - min);
        var cuenta = new int[cajas];
        for (int i = 0; i < valores.Length; i++) cuenta[(int)((valores[i][canal] - min) * escala)]++;
        int suma = 0;
        for (int c = 0; c < cajas; c++) { suma += cuenta[c]; cuenta[c] = suma; }
        for (int i = 0; i < valores.Length; i++)
            bytes[i * 2 + canal] = (byte)(255L * cuenta[(int)((valores[i][canal] - min) * escala)] / valores.Length);
    }

    [BurstCompile]
    private struct Trabajo : IJobParallelFor
    {
        [WriteOnly] public NativeArray<float2> salida;

        public void Execute(int i)
        {
            float3 p = new float3(i % Lado, i / Lado % Lado, i / (Lado * Lado)) / Lado;
            // Torcer el espacio antes de mirar el ruido: da volutas, y no nubes redondas
            float3 torcer = new float3(Perlin(p, 4, 11), Perlin(p, 4, 12), Perlin(p, 4, 13));
            float3 a = p + torcer * 0.10f, b = p + torcer * 0.06f;
            float ancho = Perlin(a, 4, 1) + Perlin(a, 8, 2) * 0.5f + Perlin(a, 16, 3) * 0.22f;
            float fino = 0f, fuerza = 1f;
            for (int o = 0; o < 3; o++, fuerza *= 0.5f)
                fino += fuerza * (Perlin(b, 6 << o, 21 + (uint)o) - 0.7f * math.abs(Perlin(b, 6 << o, 31 + (uint)o)));
            salida[i] = new float2(ancho, fino);
        }

        // Ruido de Perlin que se repite cada "celdas"
        private static float Perlin(float3 p, int celdas, uint semilla)
        {
            p *= celdas;
            float3 c = math.floor(p), f = p - c;
            int3 k = (int3)c;
            float3 u = f * f * f * (f * (f * 6f - 15f) + 10f);
            float4 bajo = new float4(Punta(k, new int3(0, 0, 0), f, celdas, semilla), Punta(k, new int3(1, 0, 0), f, celdas, semilla),
                                     Punta(k, new int3(0, 1, 0), f, celdas, semilla), Punta(k, new int3(1, 1, 0), f, celdas, semilla));
            float4 alto = new float4(Punta(k, new int3(0, 0, 1), f, celdas, semilla), Punta(k, new int3(1, 0, 1), f, celdas, semilla),
                                     Punta(k, new int3(0, 1, 1), f, celdas, semilla), Punta(k, new int3(1, 1, 1), f, celdas, semilla));
            float4 m = math.lerp(bajo, alto, u.z);
            float2 r = math.lerp(m.xy, m.zw, u.y);
            return math.lerp(r.x, r.y, u.x);
        }

        private static float Punta(int3 k, int3 esquina, float3 f, int celdas, uint semilla)
        {
            int3 c = k + esquina;
            c = ((c % celdas) + celdas) % celdas;
            uint h = math.hash(new uint4((uint3)c, semilla));
            float3 g = new float3(h & 1023, (h >> 10) & 1023, (h >> 20) & 1023) / 511.5f - 1f;
            return math.dot(math.normalizesafe(g, new float3(0f, 1f, 0f)), f - esquina);
        }
    }
}
