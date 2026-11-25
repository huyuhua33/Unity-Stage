const {game,K}=require("./sim.cjs");
// node tr.cjs room place fly  -> trajectory after launch
const [room,place,fly]=[+process.argv[2],+process.argv[3],process.argv[4]];
const a=game(room),DT=1/60;let t=0,ph=0,out=[];
for(let n=0;n<600;n++){const s=a.state;let keys=["KeyD"],tap=[];
 if(ph===0&&s.x>=place){tap=["KeyJ"];ph=1;}
 if(s.launched||s.stopped)keys=[...fly].map(k=>K[k]);
 a.run(DT,keys,tap,DT);t+=DT;const ns=a.state;
 if(ns.launched&&n%3===0)out.push(Math.round(ns.x)+","+Math.round(ns.y));
 if(ns.room!==s.room||a.diag.roomT<0.03&&t>0.2){out.push("END "+a.diag.toast);break;}}
console.log(out.join(" "));
