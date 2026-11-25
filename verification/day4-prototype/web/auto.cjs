const {game}=require("./sim.cjs");
for (const [delayBtn, fps] of [[0.8,30],[0.8,60],[0.8,144]]) {
const a=game(0);const DT=1/fps;a.run(DT,[],["KeyP"],DT);let t=0;const log=[];
while(!a.state.finished&&t<60){const r=a.state.room;a.run(DT,[],[],DT);t+=DT;if(a.state.room!==r)log.push(r+" "+t.toFixed(2));}
console.log(fps+"fps","finished",a.state.finished,t.toFixed(2),log.join(" | "));}
