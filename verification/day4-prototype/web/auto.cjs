const {game}=require("./sim.cjs");
// node auto.cjs : press P in the first room and let auto-play run every room, at three frame rates
for (const fps of [30,60,144]) {
const a=game(0);const DT=1/fps;a.run(DT,[],["KeyP"],DT);let t=0,deaths=0,prevT=0;const log=[];
while(!a.state.finished&&t<400&&a.state.auto){const r=a.state.room;a.run(DT,[],[],DT);t+=DT;if(a.state.room!==r){prevT=0;log.push(r.slice(1)+" "+a.diag.lastTimes[r].toFixed(1));}else if(a.diag.roomT<prevT-0.05){deaths++;log.push(r.slice(1)+" 死:"+a.diag.toast);}prevT=a.diag.roomT;}
console.log(fps+"fps","finished",a.state.finished,t.toFixed(1)+"s","deaths",deaths,"|",log.join(" | "));}
