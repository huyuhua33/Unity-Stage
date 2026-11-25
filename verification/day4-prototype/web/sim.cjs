const fs=require("fs"),vm=require("vm");
const src=fs.readFileSync(__dirname+"/check.js","utf8").replace("window.__day4 = {","window.__day4 = { get diag(){return {roomT,toast,room,lastTimes};},");
const noop=()=>{};const cx=new Proxy({measureText:s=>({width:s.length*10}),createRadialGradient:()=>({addColorStop:noop})},{get:(o,k)=>o[k]||noop});
function game(i){const w={};const doc={getElementById:()=>({getContext:()=>cx,addEventListener:noop,setAttribute:noop,focus:noop}),fonts:null};
vm.runInNewContext(src,{window:w,document:doc,addEventListener:noop,requestAnimationFrame:noop,performance:{now:()=>0},Image:class{},console});
const a=w.__day4;a.start();a.load(i);return a;}
const K={A:"KeyA",D:"KeyD",W:"KeyW",S:"KeyS",J:"KeyJ",_:"Space",P:"KeyP",K:"KeyK"};
// steps: [cond|seconds, hold, tap]
function play(i,steps,log=true,fly){const a=game(i);if(fly!==undefined)a.fly=fly;const DT=1/60;let t=0,ev=[];const room0=a.state.room;let prev=a.state;
 for(const [c,hold="",tap=""] of steps){let first=true;const t0=t;for(let n=0;n<2000;n++){const s=a.state;if(s.room!==room0||s.finished)break;
  if(typeof c==="number"?t-t0>=c-1e-9:c(s,a.raw))break;
  const h=a.raw.stop?.body||s.launched?(a.fly??hold):hold;
  a.run(DT,[...h].map(k=>K[k]),first?[...tap].map(k=>K[k]):[],DT);first=false;t+=DT;const ns=a.state;
  const tags=[];if(ns.room!==prev.room||ns.finished)tags.push("CLEAR "+a.diag.lastTimes[room0].toFixed(2));
  else{ if(a.diag.roomT<0.05&&t>0.1)tags.push("RESET "+a.diag.toast);
   if(ns.grade!==prev.grade)tags.push("grade"+ns.grade);if(ns.stopped&&!prev.stopped)tags.push("contact");
   if(ns.launched&&!prev.launched)tags.push("launch "+Math.round(a.raw.pl.vx)+","+Math.round(a.raw.pl.vy));
   if(!ns.launched&&prev.launched)tags.push("endlaunch");if(ns.broken!==prev.broken)tags.push("broken"+ns.broken);
   if(ns.guards!==prev.guards)tags.push("guards"+ns.guards);if(ns.bodies.length!==prev.bodies.length)tags.push("bodies"+ns.bodies.length);}
  if(tags.length&&log)console.log(t.toFixed(2),tags.join(" "),"xy",Math.round(ns.x),Math.round(ns.y),ns.bodies.map(b=>Math.round(b.x)).join());
  prev=ns;if(tags.some(x=>x.startsWith("RESET")||x.startsWith("CLEAR")))return {t,tags,a};}}
 if(log)console.log("end",t.toFixed(2),Math.round(a.state.x),Math.round(a.state.y));return {t,a};}
module.exports={game,play,K};
