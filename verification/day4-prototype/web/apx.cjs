const {game}=require("./sim.cjs");
// node apx.cjs room from to : print x,y every 2 frames of auto-play between times
const room=+process.argv[2],from=+process.argv[3],to=+process.argv[4],a=game(room),DT=1/60;a.run(DT,[],["KeyP"],DT);let t=0,o=[];
for(let n=0;t<to;n++){a.run(DT,[],[],DT);t+=DT;const s=a.state;if(t>=from&&n%2===0)o.push(Math.round(s.x)+","+Math.round(s.y)+(s.launched?"L":""));}
console.log(o.join(" "));
