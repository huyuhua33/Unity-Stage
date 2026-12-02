// Headless runner: builds the game straight from v3-script.js + rooms/*.json (no build step), fakes the canvas, steps frames.
const fs=require("fs"),vm=require("vm"),path=require("path");
function source(){const dir=path.join(__dirname,"rooms"),rooms=[],plans={};
 for(const f of fs.readdirSync(dir).filter(f=>f.endsWith(".json")).sort()){const r=JSON.parse(fs.readFileSync(path.join(dir,f),"utf8"));plans[r.id]=r.plan;delete r.plan;rooms.push(r);}
 const js=fs.readFileSync(path.join(__dirname,"v3-script.js"),"utf8").replace("/*ROOMS*/",JSON.stringify(rooms)).replace("/*SPRITES*/","{}").replace("/*PLANS*/",JSON.stringify(plans));
 return {rooms,js:js.replace("window.__day4 = {","window.__day4 = { get diag(){return {roomT,toast,room,lastTimes,world,trains,trash,carts,lastDie};},")};}
const noop=()=>{};const cx=new Proxy({measureText:s=>({width:s.length*10}),createRadialGradient:()=>({addColorStop:noop}),createLinearGradient:()=>({addColorStop:noop})},{get:(o,k)=>o[k]||noop});
// game(i): i is a room index, or a room id like "L4-7" / "7"
function game(i){const {rooms,js}=source();if(typeof i==="string"&&isNaN(+i)){const s=i;i=rooms.findIndex(r=>r.id===s);if(i<0)i=rooms.findIndex(r=>r.id==="L4-"+s);}else if(typeof i==="string")i=rooms.findIndex(r=>r.id==="L4-"+(+i));
 if(i<0)throw new Error("no such room");const w={};const doc={getElementById:()=>({getContext:()=>cx,addEventListener:noop,setAttribute:noop,focus:noop}),fonts:null};
 vm.runInNewContext(js,{window:w,document:doc,addEventListener:noop,requestAnimationFrame:noop,performance:{now:()=>0},Image:class{},console});
 const a=w.__day4;a.start();a.load(i);return a;}
module.exports={game,source,K:{A:"KeyA",D:"KeyD",W:"KeyW",S:"KeyS",J:"KeyJ",_:"Space",P:"KeyP",K:"KeyK"}};
