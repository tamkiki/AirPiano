"""Prepare real recordings. Requires numpy and ffmpeg.
Sources/licenses: Reference/Instruments. Kantele sample data retain GPL-3.0.
"""
import json,subprocess,wave,sys
from pathlib import Path
import numpy as np
ROOT=Path(__file__).resolve().parents[2]
SOURCE=ROOT/'Reference/Instruments'
OUT=ROOT/'Assets/Audio/Resources/Instruments'
PACK=Path(__file__).resolve().parent
packaged=(PACK/'Kantele').is_dir()
if packaged:SOURCE=PACK;OUT=PACK/'Rebuilt'
RATE=24000
entries=[]
def note_number(name):
    return 12*(int(name[-1])+1)+{'C':0,'D':2,'E':4,'F':5,'G':7,'A':9,'B':11}[name[0]]
def prepare(instrument,path,name,midi,measure=False):
    raw=subprocess.check_output(['ffmpeg','-v','error','-i',str(path),'-ac','1','-ar',str(RATE),'-f','f32le','-'])
    data=np.frombuffer(raw,'<f4').copy()
    rms=np.sqrt(np.convolve(data*data,np.ones(96)/96,'same'))
    start=max(0,int(np.argmax(rms>max(float(np.max(rms))*.008,.00002)))-48)
    data=data[start:start+RATE*8]
    hz=440*2**((midi-69)/12)
    if measure:
        segment=data[2400:min(len(data),36000)]
        spectrum=abs(np.fft.rfft(segment*np.hanning(len(segment)),262144))
        freq=np.fft.rfftfreq(262144,1/RATE)
        candidates=np.linspace(hz*.975,hz*1.025,1801)
        scores=sum(np.interp(candidates*h,freq,spectrum)/h for h in range(1,7))
        hz=float(candidates[np.argmax(scores)])
    data-=float(np.mean(data));data*=.8/max(.001,float(np.max(np.abs(data))))
    fade=min(1200,len(data)//8);data[-fade:]*=np.linspace(1,0,fade)
    target=OUT/instrument/(name+'.wav');target.parent.mkdir(parents=True,exist_ok=True)
    with wave.open(str(target),'wb') as stream:
        stream.setnchannels(1);stream.setsampwidth(2);stream.setframerate(RATE)
        stream.writeframes(np.clip(data*32767,-32767,32767).astype('<i2').tobytes())
    entries.append(dict(instrument=instrument,resource=f'Instruments/{instrument}/{name}',midi=midi,rootHz=round(hz,5)))
    print(instrument,name,'root',round(hz,3),'Hz','seconds',round(len(data)/RATE,2))
if not packaged and '--kantele-only' not in sys.argv:
    guitar=SOURCE/'Guitar/Full/SpanishClassicalGuitar-SFZ-20190618/samples'
    for name in ['C3','E3','G3','A3','C4','E4','G4','A4','C5','E5','G5','C6']:
        prepare('Guitar',guitar/(name+'.wav'),name,note_number(name),True)
for index in [5,9,12,14,16,19,21,23,26,28,30,33]:
    midi=31+(index//7)*12+[0,2,4,5,7,9,10][index%7]
    prepare('Kantele',SOURCE/'Kantele'/f'{index:03d}.wav',f'K{index:03d}',midi,True)
OUT.mkdir(parents=True,exist_ok=True)
(OUT/'banks.json').write_text(json.dumps(dict(samples=entries),indent=2)+'\n',encoding='utf-8')
