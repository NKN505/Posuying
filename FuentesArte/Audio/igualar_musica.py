"""Rellena los huecos casi mudos de algunas pistas provisionales de musica.

Una seccion que entra en silencio suena a corte aunque el fundido sea bueno.
 - igualar(): sube solo los pasajes flojos, despacio (no toca los fuertes).
 - rellenar_final(): cambia un final fundido a silencio por musica de la misma
   pista, para que el bucle no tenga hueco. La duracion no cambia.
Uso: python igualar_musica.py <carpeta Originals/SFX> <carpeta de salida>
"""
import os
import sys
import numpy as np
import soundfile as sf
from scipy.ndimage import gaussian_filter1d
from scipy.signal import butter, fftconvolve, sosfilt

PASO = 0.1


def igualar(x, sr, fuerza=0.95, tope=24.0):
    y = sosfilt(butter(1, 120, "hp", fs=sr, output="sos"), x.mean(1))
    n = int(sr * PASO)
    pot = np.array([(y[i:i + n] ** 2).mean() for i in range(0, len(y), n)])
    db = 10 * np.log10(gaussian_filter1d(pot, 0.4 / PASO, mode="wrap") + 1e-9)
    ref = 10 * np.log10((y ** 2).mean())
    sube = np.clip((ref - db) * fuerza, 0, tope)
    sube = gaussian_filter1d(sube, 0.35 / PASO, mode="wrap")
    g = np.interp(np.arange(len(x)), np.arange(len(sube)) * n + n / 2, sube, period=len(x))
    return x * (10 ** (g / 20))[:, None]


def rellenar_final(x, sr, segundos, cruce=0.5):
    fin, c = len(x), int(cruce * sr)
    j = fin - int(segundos * sr)                       # aqui empieza el relleno
    p = 2 * sr
    m = x.mean(1)
    patron = m[j - p:j]
    zona = m[: j - p - int((segundos + 5) * sr)]       # donde buscar un pasaje parecido
    corr = fftconvolve(zona, patron[::-1], mode="valid")
    ener = np.sqrt(fftconvolve(zona ** 2, np.ones(p), mode="valid").clip(1e-6))
    k = int(np.argmax(corr / ener)) + p
    trozo = x[k - c:k + fin - j].copy()
    t = np.linspace(0, np.pi / 2, c)[:, None]
    y = x.copy()
    y[j - c:j] = x[j - c:j] * np.cos(t) + trozo[:c] * np.sin(t)
    y[j:] = trozo[c:]
    b = int(0.02 * sr)
    y[-b:] *= np.linspace(1, 0, b)[:, None]            # sin chasquido al dar la vuelta
    return y


if __name__ == "__main__":
    ent, sal = sys.argv[1], sys.argv[2]
    os.makedirs(sal, exist_ok=True)
    for nombre, hacer in {
        "Mus_Urbano_Calle_Peligro": igualar,
        "Mus_Pueblo_Calle_Exploracion": igualar,
        "Mus_Militar_Calle_Peligro": lambda x, sr: rellenar_final(x, sr, 5.5),
        "Mus_Pueblo_Calle_Combate": lambda x, sr: rellenar_final(x, sr, 2.5),
    }.items():
        x, sr = sf.read(os.path.join(ent, nombre + ".wav"), always_2d=True)
        y = hacer(x, sr)
        y *= min(1.0, 0.95 / np.abs(y).max())
        assert len(y) == len(x)
        sf.write(os.path.join(sal, nombre + ".wav"), y, sr, subtype="PCM_16")
