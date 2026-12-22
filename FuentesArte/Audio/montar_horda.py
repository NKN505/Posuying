# Aviso de horda: un aullido solitario a lo lejos y la manada que le responde, cada vez
# mas cerca. Montado por capas con grabaciones CC0. uso: montar_horda.py <descargas> <salida>
import sys,os,glob,numpy as np,soundfile as sf
from math import gcd
from scipy.signal import resample_poly,butter,sosfilt,fftconvolve
D,OUT=sys.argv[1],sys.argv[2]; SR=48000; os.makedirs(OUT,exist_ok=True)
C=D+"/80-CC0-creature-SFX_0/"
def filtra(x,hp=0,lp=0):
    if hp: x=sosfilt(butter(2,hp,"hp",fs=SR,output="sos"),x,axis=0)
    if lp: x=sosfilt(butter(2,lp,"lp",fs=SR,output="sos"),x,axis=0)
    return x
def lee(p,tono=1.0,hp=60,lp=0):
    x,sr=sf.read(p,always_2d=True,dtype="float32"); x=x.mean(1)
    a,b=SR,int(round(sr*tono/50)*50); g=gcd(a,b); x=filtra(resample_poly(x,a//g,b//g),hp,lp)
    e=np.abs(x); i=np.where(e>e.max()*.02)[0]; x=x[i[0]:i[-1]+1]; n=min(len(x)//4,2400)
    x[:n]*=np.linspace(0,1,n); x[-n:]*=np.linspace(1,0,n); return x/np.sqrt((x**2).mean())*.1
def trozos(p):              # parte una grabacion larga en cada una de sus voces
    x,sr=sf.read(p,always_2d=True,dtype="float32"); x=x.mean(1); h=int(.05*sr)
    e=np.array([np.sqrt((x[i:i+h]**2).mean()) for i in range(0,len(x)-h,h)]); v=e>e.max()*.08; r=[]; i=0
    while i<len(v):
        if v[i]:
            j=i
            while j<len(v) and v[j:j+3].any(): j+=1
            if (j-i)*.05>.6: r.append((x[i*h:j*h],sr))
            i=j
        else: i+=1
    return r
def deja(y,x,t,db,pan):     # pan -1..1
    i=int(t*SR); n=min(len(x),len(y)-i)
    if n<=0: return
    g=10**(db/20); a=(pan+1)*np.pi/4
    y[i:i+n,0]+=x[:n]*g*np.cos(a); y[i:i+n,1]+=x[:n]*g*np.sin(a)
VOCES=sorted(glob.glob(D+"/zombies/zombies/*.wav"))+sorted(glob.glob(D+"/undead-moans/*.ogg"))
tmp=os.path.join(D,"_trozos"); os.makedirs(tmp,exist_ok=True)
for k,(x,sr) in enumerate(trozos(D+"/darsycho__zombie-moans_0.ogg")+trozos(D+"/hungry-ghoul_0.ogg")):
    f=f"{tmp}/t{k:02d}.wav"; sf.write(f,x,sr); VOCES.append(f)
print("voces",len(VOCES))
DUR=7.0
for n,(tono,resp) in enumerate([(.50,"scream_02"),(.44,"monster_06"),(.56,"roar_02")],1):
    r=np.random.default_rng(40+n); N=int(DUR*SR); lejos=np.zeros((N,2)); cerca=np.zeros((N,2))
    # 1. El que llama
    p=r.uniform(-.5,.5)
    deja(lejos,lee(C+"howl.ogg",tono,lp=2600),.05,4,p)
    deja(lejos,lee(C+resp+".ogg",tono*.95,lp=1500),.20,-7,p)
    # 2. La manada responde: cada vez mas voces, mas fuertes y menos apagadas
    for k in range(44):
        q=((k+r.random())/44)**.75; t=1.15+q*2.9
        x=lee(VOCES[r.integers(len(VOCES))],r.uniform(.55,.9),hp=90,lp=900+2200*q)
        deja(lejos if r.random()<.7 else cerca,x,t,-17+11*q+r.uniform(-3,2),r.uniform(-1,1))
    # 3. Un gruñido muy grave debajo
    for k in range(5): deja(cerca,lee(C+["monster_04","monster_07"][k%2]+".ogg",.5,hp=32,lp=220),1.4+k*.65,-6+k,r.uniform(-.2,.2))
    # Eco de calle grande: ruido que se apaga
    m=int(2.6*SR); ir=r.standard_normal((m,2))*np.exp(-np.arange(m)/SR*2.6)[:,None]; ir[:int(.02*SR)]*=.2; ir=filtra(ir,150,2400); ir/=np.sqrt((ir**2).sum(0))
    eco=np.stack([fftconvolve(lejos[:,c]+.35*cerca[:,c],ir[:,c])[:N] for c in (0,1)],1)
    y=filtra(lejos*.45+cerca*.8+eco*.9,35)
    f=np.ones(N); a=int(4.5*SR); f[a:]=np.cos(np.linspace(0,np.pi/2,N-a))**1.5; f[:240]=np.linspace(0,1,240); y*=f[:,None]
    y=np.tanh(y/np.abs(y).max()*1.5); z=filtra(y,200).mean(1)
    m=max(np.sqrt((z[i:i+19200]**2).mean()) for i in range(0,N-19200,4800)); y*=min(10**(-18/20)/m,.85/np.abs(y).max())
    sf.write(f"{OUT}/Horda_Aviso_{n:02d}.wav",y.astype("float32"),SR,subtype="PCM_16")
    print(n,"pico",round(float(np.abs(y).max()),2),"medio s:",[int(20*np.log10(np.sqrt((y[i:i+24000]**2).mean())+1e-9)) for i in range(0,N,24000)])
