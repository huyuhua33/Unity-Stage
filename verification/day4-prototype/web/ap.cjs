const {game}=require("./sim.cjs");
// node ap.cjs room [fps] : run P auto-play in one room, log events
const room=+process.argv[2],fps=+(process.argv[3]||60),a=game(room),DT=1/fps;a.run(DT,[],["KeyP"],DT);let t=0,prev=a.state;
while(t<25){a.run(DT,[],[],DT);t+=DT;const s=a.state;const tg=[];
 if(s.room!==prev.room||s.finished){console.log(t.toFixed(2),"CLEAR");break;}
 if(a.diag.roomT<0.03&&t>0.2)tg.push("RESET "+a.diag.toast);
 if(s.grade!==prev.grade)tg.push("grade"+s.grade);if(s.launched!==prev.launched)tg.push(s.launched?"launch":"endlaunch");
 if(s.bodies.length!==prev.bodies.length)tg.push("bodies"+s.bodies.length);if(s.broken!==prev.broken)tg.push("broken"+s.broken);if(s.guards!==prev.guards)tg.push("guards"+s.guards);if(s.step!==prev.step)tg.push("step"+s.step);
 if(tg.length)console.log(t.toFixed(2),tg.join(" "),"xy",Math.round(s.x),Math.round(s.y));prev=s;}
