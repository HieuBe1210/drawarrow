"""Create original effects and a complete, evidence-linked reference audit.
No samples from the reference recordings are copied into the generated clips.
"""
from pathlib import Path
import math, random, wave, struct, json, html, uuid, collections, argparse
parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument('--audio-only', action='store_true', help='Generate clips without the external reference audit.')
args = parser.parse_args()
ROOT=Path(__file__).resolve().parents[2]
REF=Path('/Users/alphasoft/Documents/ChatGPT/arrow/GOGO-Blast-1.4.7-sounds')
OUT=ROOT/'Assets/Resources/Audio/Designed'; OUT.mkdir(parents=True,exist_ok=True)
REPORT=ROOT/'Verification/Audio'; REPORT.mkdir(parents=True,exist_ok=True)
# cue, reference recording, trigger, synthesis, duration, notes (MIDI)
SPECS=[
('common_click_soft','arrow_sfx_ui_click','Mọi nút UI khi bấm','tap',.065,[79]),
('arrow_click','gp_arrowclick','Chạm mũi tên','tap',.045,[74]),
('arrow_out_soft','gp_arrowwhoosh_short','Mũi tên thoát khỏi bàn','whoosh',.165,[76]),
('arrow_back','gp_error','Mũi tên bị chặn / va chạm','error',.22,[54,49]),
('arrow_tap','ui_click','Undo / tương tác hợp lệ trong các mode phụ','tap',.085,[72]),
('arrow_collect','arrow_sfx_gp_reward_collect','Thu thập vật phẩm','chime',.46,[79,86]),
('result_pass','arrow_sfx_gp_win','Thắng level, bắt đầu ăn mừng','chime',1.08,[72,76,79,84]),
('result_fireworks','gp_firework','Pháo giấy cuối level','burst',.62,[48]),
('result_fail','gp_lose','Hết tim / thua level','chime',.72,[64,60,55]),
('level_start','gp_start','Bắt đầu level','chime',.46,[60,67,72]),
('hint_reveal','gp_hint','Áp dụng Hint thành công','chime',.42,[83,90]),
('ice_break','arrow_sfx_gp_obstacle_icebreak','Một lớp băng được phá','ice',.28,[91]),
('key_unlock','arrow_sfx_gp_obstacle_safe_break','Chìa khóa thoát bàn và mở khóa','unlock',.44,[67,79]),
('combo','gp_combocheer_short','Đạt combo 3/6/9… trong level','chime',.32,[79,83,86]),
('daily_open','arrow_sfx_gp_dailystreak','Mở popup Daily Win','chime',.58,[72,79,83]),
('daily_progress','arrow_sfx_gp_dailystreak_point','Lần thắng đầu tiên trong ngày được ghi nhận','chime',.35,[81,88]),
('daily_claim','arrow_sfx_gp_dailystreak_gift','Claim quà Daily Win thành công','chime',.72,[76,79,84,88]),
('daily_page','ui_tab','Đổi tháng Daily Challenge','whoosh',.13,[72]),
('cup_earned','win-trophy','Hoàn thành đủ ngày và nhận cúp tháng','chime',1.15,[67,74,79,83,86]),
('rank_open','ui_rank_open','Mở Event Cup / Leaderboards','chime',.42,[60,67,76]),
('rank_rise','arrow_sfx_gp_rankup_lift','Bắt đầu chuyển động tăng hạng sau level','rise',.8,[65]),
('rank_land','arrow_sfx_gp_rankup_1','Chốt vị trí mới cao hơn','chime',.48,[74,81]),
('rank_top3','arrow_sfx_gp_rankup_2','Chốt hạng mới trong top 3','chime',.85,[72,79,84,88]),
('weekly_reward','arrow_sfx_gp_reward_collect','Cộng thưởng Cup tuần cũ vào Hint','chime',.8,[67,74,79,86]),
('daily_calendar','arrow_sfx_gp_daily_greeting','Mở lịch Daily Challenge','chime',.48,[72,76,83]),
]
manifest=[]
for index,(cue,reference,trigger,kind,duration,notes) in enumerate(SPECS):
 rate=44100; n=round(duration*rate); data=[0.0]*n; rng=random.Random(291+index); phase=low=slow=0
 def freq(note):return 440*2**((note-69)/12)
 if kind in ('chime','unlock'):
  for j,note in enumerate(notes):
   start=duration*.48*j/max(1,len(notes)-1); tail=duration-start
   for i in range(round(start*rate),n):
    t=i/rate-start; u=t/tail; env=min(1,t/.006)*(1-u)**2*math.exp(-t*2)
    ph=2*math.pi*freq(note)*t
    data[i]+=.16*env*(math.sin(ph)+.22*math.sin(ph*2)+.06*math.sin(ph*3.01))
 for i in range(n):
  t=i/rate; u=i/(n-1); noise=rng.uniform(-1,1);low+=.19*(noise-low);slow+=.023*(noise-slow)
  if kind=='tap':
   env=min(1,t/.0015)*math.exp(-t*90)*(1-u)**2
   data[i]=env*(.65*math.sin(2*math.pi*freq(notes[0])*t)+.35*low)
  elif kind in ('whoosh','rise'):
   env=math.sin(math.pi*u)**1.5*(1-u*.6)
   phase+=2*math.pi*(freq(notes[0])*(1+u*1.5))/rate
   data[i]=env*((low-slow)*.7+math.sin(phase)*(.08 if kind=='whoosh' else .15))
  elif kind=='error':
   phase+=2*math.pi*(210-95*u)/rate
   data[i]=min(1,t/.004)*math.exp(-t*16)*(1-u)**2*(math.sin(phase)+.13*math.sin(phase*2.9))
  elif kind=='burst':
   # Rounded confetti rustle: soften the attack, filter the hiss and omit the bass bang.
   env=math.sin(math.pi*.5*min(1,t/.018))**2*math.exp(-t*10)*(1-u)**2
   data[i]=env*(low*.9+noise*.04)
  elif kind=='ice':
   env=min(1,t/.002)*math.exp(-t*20)*(1-u)**2
   data[i]=env*(noise*.5+low*.3+math.sin(2*math.pi*2800*t)*.1)
  elif kind=='unlock':data[i]+=(low*.25)*math.exp(-t*45)*min(1,t/.002)
 peak=max(abs(v) for v in data);gain=(.22 if kind=='burst' else .32 if kind=='ice' else .28)/peak
 data=[v*gain for v in data];data[0]=data[-1]=0
 path=OUT/(cue+'.wav')
 with wave.open(str(path),'wb') as w:
  w.setparams((1,2,rate,n,'NONE','not compressed'));w.writeframes(b''.join(struct.pack('<h',round(v*32767)) for v in data))
 meta=Path(str(path)+'.meta')
 if not meta.exists():meta.write_text('fileFormatVersion: 2\nguid: '+uuid.uuid4().hex+'\n')
 manifest.append(dict(cue=cue,reference=reference,trigger=trigger,file=str(path.relative_to(ROOT)),duration=n/rate,peak=max(map(abs,data)),rms=math.sqrt(sum(v*v for v in data)/n),clippedSamples=sum(abs(v)>=1 for v in data)))
folder=Path(str(OUT)+'.meta')
if not folder.exists():folder.write_text('fileFormatVersion: 2\nguid: '+uuid.uuid4().hex+'\nfolderAsset: yes\n')
if args.audio_only:
 report=REPORT/'sound-application-map.json'
 if report.exists():
  audit=json.loads(report.read_text())
  generated={sound['cue']:sound for sound in manifest}
  for sound in audit['newSounds']:
   if sound['cue'] in generated: sound.update(generated[sound['cue']])
  report.write_text(json.dumps(audit,ensure_ascii=False,indent=2))
 print(json.dumps({'generatedCues':len(manifest)}))
 raise SystemExit(0)
source=json.loads((REF/'sound-map.json').read_text())
byref={s['reference']:s for s in manifest}
# Families share a new cue only where they describe the same existing action.
def match(name):
 if name in byref:return byref[name]
 rules=[(('arrowwhoosh','allow-longPress-lockNum'),'arrow_out_soft'),(('arrowclick',),'arrow_click'),
 (('error','write-error'),'arrow_back'),(('dailystreak_gift',),'daily_claim'),(('dailystreak_point',),'daily_progress'),
 (('dailystreak',),'daily_open'),(('rankup_lift',),'rank_rise'),(('rankup_2',),'rank_top3'),(('rankup_1',),'rank_land'),
 (('win-trophy','monthreward'),'cup_earned'),(('firework',),'result_fireworks'),(('combocheer','gp_ncombo'),'combo'),
 (('gp_hint',),'hint_reveal'),(('icebreak',),'ice_break'),(('safe_break',),'key_unlock'),
 (('ui_click','click-button','ui_switch'),'common_click_soft'),(('__no_generic_tab_mapping__',),'daily_page'),
 (('gp_lose','gamefail'),'result_fail'),(('gamesucceed','arrow_sfx_gp_win','gp_win'),'result_pass')]
 if any(x in name for x in ('bgm','vo_','amb_')):return None
 for tokens,cue in rules:
  if any(t in name for t in tokens):return next(s for s in manifest if s['cue']==cue)
 return None
rows=[]
for r in source:
 m=match(r['name']);refs=r.get('references',[])
 status='Đã ghép vào vị trí tương ứng' if m else 'Chưa có vị trí tương ứng được xác nhận trong game hiện tại'
 if not refs:status=('Biến thể cùng nhóm; ' if m else '')+'Chưa có call-site xác nhận trong báo cáo gốc'
 if any(t in r['name'] for t in ('bgm','amb_','vo_')) and not m:status='Chưa tích hợp: game hiện chưa có hệ thống nhạc nền / ambience / giọng đọc tương ứng'
 location='Vị trí chưa xác định'
 text=(r['name']+' '+str(refs)).lower()
 for tokens,label in [
  (('halloween',),'Sự kiện Halloween / trang trí'),(('knit','embroidery','cat_puzzle'),'Knit Jigsaw / ghép tranh mèo'),
  (('ipcat','arrowcat'),'Mèo trong level / màn kết quả'),(('travel','postcard'),'Travel / bộ sưu tập du lịch'),
  (('island','animal','start_flyin'),'Island Hop / chủ đề động vật'),(('dailyquest','dailytask'),'Nhiệm vụ hằng ngày'),
  (('dailystreak','dailywin'),'Daily Win'),(('trophy','monthreward'),'Nhận cúp Daily Challenge'),
  (('rank','chest','score'),'Bảng hạng / điểm / quà'),(('obstacle',),'Vật cản trong level'),
  (('whoosh','arrowclick','musicarrow'),'Chạm / giải phóng mũi tên'),(('combo','praise','inspire','vo_'),'Combo / lời khen'),
  (('bgm','amb_'),'Nhạc nền / ambience'),(('win','star_','firework','gamesucceed'),'Kết quả thắng / sao / pháo'),
  (('lose','fail','error'),'Va chạm / thua'),(('ui_','click','switch'),'Giao diện / nút / chuyển trang')]:
  if any(t in text for t in tokens):location=label;break
 rows.append(dict(sourceLocation=location,source=r['name'],wav=r.get('exports',[]),events=r.get('events',[]),sourceReferences=refs,
  originalDuration=r.get('duration'),status=status,newCue=m['cue'] if m else None,target=m['trigger'] if m else None))
summary=dict(sourceClips=len(rows),sourceEvents=len(json.loads((REF/'AudioData.json').read_text())['Events']),newCues=len(manifest),mappedSourceVariants=sum(bool(r['newCue']) for r in rows),evidence='Static supplied sound map + current source call sites; not an original-game listening/runtime verification')
(REPORT/'sound-application-map.json').write_text(json.dumps(dict(summary=summary,newSounds=manifest,allSourceClips=rows),ensure_ascii=False,indent=2))
e=html.escape
parts=['<!doctype html><html lang="vi"><meta charset="utf-8"><title>Arrow — đối chiếu âm thanh</title><style>body{font:16px/1.5 system-ui;background:#f3f5f9;color:#20324a;max-width:1200px;margin:32px auto;padding:20px}article,details{background:white;border-radius:14px;padding:20px;margin:14px 0}audio{width:300px}table{width:100%;border-collapse:collapse}td,th{padding:12px;border-bottom:1px solid #ddd;text-align:left}code{overflow-wrap:anywhere}</style>',f'<h1>{len(rows)} clip gốc → {len(manifest)} sound mới</h1><p>Vị trí dựa trên báo cáo code gốc và source game hiện tại. Nhiều biến thể dùng chung một cue mới. File mới được tổng hợp độc lập, không lấy mẫu từ bản gốc. Chưa xác nhận độ giống bằng nghe so sánh.</p><h2>Sound mới và vị trí trong game</h2>']
for m in manifest:
 parts.append(f'<article><b>{e(m["cue"])}</b> — {e(m["trigger"])}<p>Tham chiếu: {e(m["reference"])} · {m["duration"]:.2f}s</p><audio controls preload="none" src="../../{e(m["file"])}"></audio></article>')
parts.append('<h2>Đủ 328 clip gốc</h2>')
for r in rows:
 refs=r['sourceLocation']+' — '+'; '.join(f'{x.get("file", "")}:{x.get("line", "")}' for x in r['sourceReferences']) or 'Không có call-site trong báo cáo'
 parts.append(f'<details><summary>{e(r["source"])} — {e(r["newCue"] or "Chưa áp dụng")}</summary><p>{e(r["status"])}</p><p>{e(r["target"] or "")}</p><code>{e(refs)}</code></details>')
parts.append('</html>');(REPORT/'sound-application-map.html').write_text('\n'.join(parts))
print(json.dumps(summary))
