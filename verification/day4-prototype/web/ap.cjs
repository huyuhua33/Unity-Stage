const {game}=require("./sim.cjs");
// node ap.cjs room [fps] [trace] : run P auto-play in one room (0-19), log events; trace prints x,y every 0.1 s
const room=process.argv[2],fps=+(process.argv[3]||60),trace=process.argv[4],a=game(String(room)),DT=1/fps;a.run(DT,[],["KeyP"],DT);let t=0,prev=a.state,n=0;
while(t<90){a.run(DT,[],[],DT);t+=DT;n++;const s=a.state;const tg=[];
 if(s.room!==prev.room||s.finished){console.log(t.toFixed(2),"CLEAR",a.diag.lastTimes[prev.room].toFixed(2));process.exit(0);}
 if(a.diag.roomT<0.03&&t>0.2){console.log(t.toFixed(2),"RESET",a.diag.toast,"step",prev.step,"xy",Math.round(prev.x),Math.round(prev.y));process.exit(1);}
 if(s.grade!==prev.grade)tg.push("grade"+s.grade);if(s.world!==prev.world)tg.push("world"+s.world);if(s.launched!==prev.launched)tg.push(s.launched?"launch":"endlaunch");
 if(s.bodies.length!==prev.bodies.length)tg.push("bodies"+s.bodies.length);if(s.broken!==prev.broken)tg.push("broken"+s.broken);if(s.guards!==prev.guards)tg.push("guards"+s.guards);if(s.step!==prev.step)tg.push("step"+s.step);
 if(tg.length||(trace&&n%Math.round(fps/10)===0))console.log(t.toFixed(2),tg.join(" "),"xy",Math.round(s.x),Math.round(s.y));prev=s;}
console.log("TIMEOUT xy",Math.round(prev.x),Math.round(prev.y),"step",prev.step);process.exit(1);
