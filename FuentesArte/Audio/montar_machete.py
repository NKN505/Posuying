# Monta por capas los sonidos del machete con grabaciones CC0. uso: montar_machete.py <descargas> <salida>
import sys,os,glob,numpy as np,soundfile as sf
from math import gcd
from scipy.signal import resample_poly,butter,sosfilt
D,OUT=sys.argv[1],sys.argv[2]; SR=48000; os.makedirs(OUT,exist_ok=True)
RPG=D+"/80-CC0-RPG-SFX_0/"; TOA=D+"/wet_towel_on_body/wet_towel_on_body/wet_towel_on_body-%02d.flac"
HIT=D+"/independent_nu_ljudbank-hits_and_punches/hits/hit%02d.mp3.flac"; SWO=D+"/swoshes/swosh-%02d.flac"
PUN=D+"/qubodupPunch/qubodupPunch/qubodupPunch%02d.flac"; ESP=D+"/sword_-_starninjas_1/sword - StarNinjas/sword.%d.ogg"
SPL=sorted(glob.glob(D+"/independent_nu_ljudbank-wet_squish_slurp_impacts/impsplat/*"))
FRE=D+"/fresh_meat_audio_0/Fresh Meat Audio/fresh_meat_%s.ogg"
def lee(p,tono=1.0,hp=0,lp=0):
    x,sr=sf.read(p,always_2d=True,dtype="float32"); x=x.mean(1)
    a,b=SR,int(round(sr*tono/50)*50); g=gcd(a,b); x=resample_poly(x,a//g,b//g)
    if hp: x=sosfilt(butter(2,hp,"hp",fs=SR,output="sos"),x)
    if lp: x=sosfilt(butter(2,lp,"lp",fs=SR,output="sos"),x)
    e=np.abs(x); i=np.where(e>e.max()*.01)[0]; x=x[i[0]:i[-1]+1]
    return x/np.abs(x).max()
def pico(x):
    h=240; e=np.convolve(x*x,np.ones(h)/h,"same"); return int(e.argmax())
# capas: (audio, dB, retraso ms del pico respecto al pico comun, dur maxima s)
def mezcla(capas,maxdur,nombre,antes=None):
    ps=[pico(c[0]) for c in capas]; ini=[int(c[2]*48)-p for c,p in zip(capas,ps)]; t0=min(ini)
    y=np.zeros(max(i-t0+len(c[0]) for i,c in zip(ini,capas)))
    for i,c in zip(ini,capas): y[i-t0:i-t0+len(c[0])]+=c[0]*10**(c[1]/20)
    e=np.abs(y); k=np.where(e>e.max()*.006)[0]; y=y[max(0,k[0]-48):k[-1]+1][:int(maxdur*SR)]
    if antes is not None: y=y[max(0,pico(y)-int(antes*48)):]
    f=min(len(y)//3,int(.06*SR)); y[-f:]*=np.linspace(1,0,f)**2; y[:48]*=np.linspace(0,1,48)
    y=np.tanh(y/np.abs(y).max()*1.6)
    # Todas las variantes igual de fuertes al oido (-18 dB en su mejor decima de segundo)
    z=sosfilt(butter(1,300,'hp',fs=SR,output='sos'),y); m=max(np.sqrt((z[i:i+4800]**2).mean()) for i in range(0,max(1,len(z)-4800),2400))
    y*=min(10**(-18/20)/m,.89/np.abs(y).max())
    sf.write(f"{OUT}/{nombre}.wav",y.astype("float32"),SR,subtype="PCM_16"); return len(y)/SR
def trozo(p,k,dur=.7):      # k-esimo tramo humedo de una grabacion larga
    x=lee(p,hp=90); n=int(dur*SR); m=max(1,(len(x)-n)//6); e=[(np.square(x[i:i+n]).mean(),i) for i in range(0,max(1,len(x)-n),m)]
    i=sorted(e,reverse=True)[k%len(e)][1]; y=x[i:i+n].copy(); y[:480]*=np.linspace(0,1,480); y[-9600:]*=np.linspace(1,0,9600); return y/np.abs(y).max()
T=[1,.94,1.06,.97,1.03]
for n,(s,m) in enumerate([(12,1),(14,3),(15,4),(16,7),(17,1),(20,3),(22,4),(11,7)],1):
    mezcla([(lee(SWO%s,.92),0,0),(lee(ESP%m,.8,hp=2500),-17,8),(lee(SWO%s,1.7,hp=500),-8,-5)],.45,f"Machete_Aire_{n:02d}")
for n,(t,t2,p,b) in enumerate([(8,4,1,1),(15,12,3,2),(17,5,4,3),(23,6,5,1),(18,34,1,2),(28,35,3,3),(30,39,4,1),(16,25,5,2),(20,13,1,3),(40,38,4,1)],1):
    mezcla([(lee(TOA%t,.9),0,0),(lee(TOA%t,1.35,hp=1500),-5,-6),(lee(TOA%t2,.72,lp=3500),-7,18),(lee(PUN%p,.85,lp=1800),-10,4),(lee(RPG+f"blade_{b:02d}.ogg",.85),-9,-12)],.6,f"Machete_Corte_{n:02d}",28)
buenos=[s for s in SPL][:7]
for n in range(1,9):
    s=buenos[(n-1)%len(buenos)]; g=T[n%5]*(.85 if n>7 else 1)
    mezcla([(lee(s,.92*g,hp=70),0,0),(trozo(FRE%["008","002","006","001","007","003","010","005"][n-1],n%3,.5),-9,150),(lee(RPG+f"creature_slime_{(n-1)%4+1:02d}.ogg",.8),-14,40)],.85,f"Machete_Salpicadura_{n:02d}",60)
for n,(a,b) in enumerate([(22,5),(21,4),(29,34),(27,12),(28,6),(26,5)],1):
    mezcla([(lee(HIT%a,.9),0,0),(lee(TOA%b,.6,lp=1200),-9,10)],.45,f"Machete_Empujon_{n:02d}",35)
for n in range(1,7):
    s=buenos[(n*3)%len(buenos)]; q=buenos[(n*3+2)%len(buenos)]
    mezcla([(lee(s,.8,hp=50),0,0),(lee(q,1.05,hp=200),-5,130),(trozo(FRE%["002","008","001","006","007","005"][n-1],n%4,1.1),-6,420)],1.6,f"Gore_Chorro_{n:02d}",60)
