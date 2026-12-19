#if NET10_0_OR_GREATER
namespace Server.Game.Storage;
internal static class LabPage
{
    public const string Html = """
<!doctype html><html lang="ko"><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<title>Dawn · 전투 분석</title>
<style>body{margin:5vw auto;width:min(1100px,92%);background:#101521;color:#e1e8f4;font:15px/1.6 system-ui}small,strong{color:#70e1d3}h1{margin:6px 0 20px}section{display:flex;gap:10px;flex-wrap:wrap}article,table{background:#192131;border-radius:10px}article{padding:14px;flex:1;min-width:100px}strong{font-size:25px;display:block}table{width:100%;white-space:nowrap;border-collapse:collapse}td,th{padding:10px;text-align:left;border-bottom:1px solid #314056}div{overflow:auto}p{color:#aebad2}button{float:right;background:#70e1d3;color:#112233;padding:9px;border:0;border-radius:5px}</style>
<button onclick="refresh()">새로고침</button><small>PROJECT DAWN　/　LOCAL</small><h1>깨어난 숲 극 · 전투 분석</h1>
<section id="stats"></section><p id="statusline"></p>
<h2>보스 동작별 피해</h2><p>서버 스냅샷 사이에 체력이 감소한 횟수입니다. 한 구간에 여러 번 맞거나 회복하면 실제 타격 수와 다를 수 있습니다.</p>
<div><table><thead><tr><th>페이즈<th>동작 ID<th>관측 수<th>체력 감소 횟수<th>감소량<th>사망</tr></thead><tbody id="actions"></tbody></table></div>
<h2>최근 전투</h2><div><table><thead><tr><th>종료 시각<th>직업<th>결과<th>시간<th>스냅샷</tr></thead><tbody id="runs"></tbody></table></div>
<script>
function draw(id,rows){const el=document.getElementById(id);el.replaceChildren();for(const values of rows){const row=el.insertRow();for(const v of values)row.insertCell().textContent=v}}
async function refresh(){try{const res=await fetch('/api/lab/report');if(!res.ok)throw Error();const r=await res.json();
stats.replaceChildren();for(const [name,value] of Object.entries({'접속 중':r.online??'—','최근 전투':r.runs,'클리어':r.clears,'경매장 캐시 적중':r.cacheHits,'전송 대기':r.pending,'로컬 저장 실패':r.dropped,'재시도':r.errors})){let box=document.createElement('article');box.textContent=name;box.appendChild(document.createElement('strong')).textContent=value;stats.append(box)}
statusline.textContent='최근 최대 100건 · 30일 보관 · 캐시와 오류 수는 서버 시작 이후 집계 · '+new Date().toLocaleTimeString();
draw('actions',r.actions.map(a=>[a.phase,a.action,a.samples,a.losses,a.hp,a.deaths]));
draw('runs',r.recent.map(x=>[new Date(x.EndUtc).toLocaleString(),x.Jobs.join(' · '),x.Outcome,(x.Ticks/60).toFixed(1)+'초',x.SnapshotCount]))}
catch{
 statusline.textContent='분석 DB 연결 실패 · 이전 전투 결과가 남아 있을 수 있습니다.';
 try{
  const state=await fetch('/api/lab/outbox').then(x=>x.json());
  stats.replaceChildren();
  statusline.textContent+=' 전송 대기 '+state.pending+'건 · 재시도 '+state.retries+'회 · 로컬 저장 실패 '+state.failed+'건';
 }catch{}
}}
refresh()</script></html>
""";
}
#endif