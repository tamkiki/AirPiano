"""Measure tuning centres without removing recorded vibrato or string beating.
Source mode writes a runtime root-frequency map; --outputs audits actual Unity WAVs.
"""
import csv,json,math,subprocess,sys
from pathlib import Path
import numpy as np
from scipy.signal import resample_poly
ROOT=Path(__file__).resolve().parents[2]
PACK=Path(__file__).resolve().parent
PACKAGED=(PACK/'Kantele').is_dir()
ASSETS=ROOT/'Assets/Audio/Resources'
if PACKAGED:ROOT=PACK;ASSETS=PACK/'Rebuilt'
RATE=48000
def decode(path):
    return np.frombuffer(subprocess.check_output(['ffmpeg','-v','error','-i',str(path),'-ac','1','-ar',str(RATE),'-f','f32le','-']),'<f4').copy()
def centres(data,expected):
    rate=RATE*2;data=resample_poly(data,2,1);size=16384
    rms=np.sqrt(np.convolve(data*data,np.ones(96)/96,'same'))
    onset=int(np.argmax(rms>max(float(rms.max())*.015,.00003)))
    frames=[]
    for seconds in np.arange(.16,min(1.12,(len(data)-onset-size)/rate),.065):
        start=onset+round(seconds*rate);x=data[start:start+size].astype(float);x-=np.mean(x)
        if np.sqrt(np.mean(x*x))<.0002:continue
        lo=max(2,math.floor(rate/(expected*1.04)));hi=math.ceil(rate/(expected*.96))
        lags=np.arange(lo-1,hi+2)
        corr=[]
        for lag in lags:
            a=x[:-lag];b=x[lag:];corr.append(np.dot(a,b)/max(1e-12,math.sqrt(np.dot(a,a)*np.dot(b,b))))
        index=1+int(np.argmax(corr[1:-1]));den=corr[index-1]-2*corr[index]+corr[index+1]
        offset=.5*(corr[index-1]-corr[index+1])/den if abs(den)>1e-12 else 0
        if corr[index]>.65:frames.append(rate/(lags[index]+np.clip(offset,-.8,.8)))
    if not frames:raise ValueError('No stable pitch near '+str(expected))
    logs=1200*np.log2(np.array(frames)/expected)
    return expected*2**(float(np.median(logs))/1200),float(np.percentile(logs,95)-np.percentile(logs,5)),len(frames)
report=ROOT/'Reports/Logs/Pitch';report.mkdir(parents=True,exist_ok=True)
if '--outputs' in sys.argv:
    rows=[]
    for path in sorted((report/'Output').glob('*.wav')):
        instrument,semi=path.stem.rsplit('_',1);expected=440*2**((int(semi)-9)/12)
        hz,spread,n=centres(decode(path),expected);cents=1200*math.log2(hz/expected)
        rows.append(dict(instrument=instrument,semitone=semi,expected_hz=expected,measured_hz=hz,error_cents=cents,vibrato_span_cents=spread,frames=n))
        print(path.name,'error',round(cents,2),'cents','natural span',round(spread,2))
    if not rows:raise ValueError('No captured Unity pitch outputs')
    with (report/'actual-output.csv').open('w',newline='',encoding='utf-8') as f:w=csv.DictWriter(f,fieldnames=rows[0].keys());w.writeheader();w.writerows(rows)
    failures=[r for r in rows if abs(r['error_cents'])>(10 if r['instrument']=='Violin' else 6)]
    print('PITCH_OUTPUT_'+('FAIL' if failures else 'PASS'),len(rows),'tones; max error',round(max(abs(r['error_cents']) for r in rows),2))
    sys.exit(bool(failures))
entries=json.loads((ASSETS/('banks.json' if PACKAGED else 'Instruments/banks.json')).read_text())['samples']
if not PACKAGED:
    for name,midi in zip(['C3','Ds3','Fs3','A3','C4','Ds4','Fs4','A4','C5'],[48,51,54,57,60,63,66,69,72]):
        entries.append(dict(instrument='Piano',resource='Piano/'+name,midi=midi,rootHz=440*2**((midi-69)/12)))
rows=[];tuning=[]
for entry in entries:
    path=ASSETS/(entry['resource'].removeprefix('Instruments/') if PACKAGED else entry['resource']);path=path.with_suffix('.mp3' if entry['instrument']=='Piano' else '.wav')
    expected=440*2**((entry['midi']-69)/12);hz,spread,n=centres(decode(path),expected)
    error=1200*math.log2(hz/entry['rootHz'])
    rows.append(dict(resource=entry['resource'],declared_hz=entry['rootHz'],measured_hz=hz,before_error_cents=error,natural_span_cents=spread,frames=n))
    tuning.append(dict(resource=entry['resource'],rootHz=round(hz,7)))
    print(entry['resource'],'correction',round(error,2),'cents','natural span',round(spread,2))
(ASSETS/('tuning.json' if PACKAGED else 'Instruments/tuning.json')).write_text(json.dumps(dict(samples=tuning),indent=2)+'\n')
with (report/'source-audit.csv').open('w',newline='',encoding='utf-8') as f:w=csv.DictWriter(f,fieldnames=rows[0].keys());w.writeheader();w.writerows(rows)
print('TUNING_MAP_READY',len(tuning),'recorded notes')
