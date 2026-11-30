// SPDX-License-Identifier: GPL-3.0-or-later
// Finite abstraction of ImeHost.Respond/CloseAll; no composition or OS semantics.
function explore(cap, ids, mutation="none") {
  const count=s=>s.toString(2).replace(/0/g,"").length;
  const events=[{kind:"close"}];
  for(let id=0;id<ids;id++) for(const kind of ["create","other","destroy"]) for(const valid of [false,true]) for(const active of [false,true]) for(const composing of [false,true]) events.push({id,kind,valid,active,composing});
  function step(s,e) {
    if(e.kind==="close") return 0;
    const bit=1<<e.id;
    if(!e.valid && mutation!=="version") return s;
    if(e.kind==="destroy") return s&~bit;
    if(s&bit) return s;
    if(e.kind!=="create"||!e.active||(e.composing&&mutation!=="composing")||(count(s)>=cap&&mutation!=="cap")) return s;
    return s|bit;
  }
  function check(s,e,t) {
    if(count(t)>cap) return "capacity";
    if(e.kind==="close") return t===0?null:"close";
    const bit=1<<e.id;
    if(!e.valid) return t===s?null:"invalid-version";
    if(e.kind==="destroy") return t===(s&~bit)?null:"destroy";
    if(t===s) {
      if(!(s&bit)&&e.kind==="create"&&e.active&&!e.composing&&count(s)<cap) return "missing-creation";
      return null;
    }
    return !(s&bit)&&e.kind==="create"&&e.active&&!e.composing&&count(s)<cap&&t===(s|bit)?null:"unexpected-creation";
  }
  const seen=new Map([[0,[]]]), q=[0];let edges=0;
  for(let i=0;i<q.length;i++) for(const e of events) {
    const s=q[i],t=step(s,e);edges++;
    const bad=check(s,e,t), trace=[...seen.get(s),{event:e,before:s,after:t}];
    if(bad) return {mutation,cap,ids,states:seen.size,edges,violation:bad,trace};
    if(!seen.has(t)){seen.set(t,trace);q.push(t);}
  }
  return {mutation,cap,ids,states:seen.size,edges,violation:null};
}
function checkCounter(regexSource) {
  const re=new RegExp(regexSource,"i");
  return ["12345","12,345","1,000","1,234,567","Total=12,345","A,123","1,234"].map(input=>{
    const m=re.exec(input);
    return {input,label:m?.[1]?.trim()??"",numericGroup:m?.[2]??null,parsed:m?m[2].replace(/[,_]/g,""):null};
  });
}
const regexSource="^(?:(.*?\\S)[\\s,;:=]+)?([0-9][0-9,_]*)\\s*(?:回|打|keys?)?\\s*$";
const results={base:"8c0853ba41efbde569875edb37ba7043893502d0",host:[explore(2,3),explore(2,3,"version"),explore(2,3,"composing"),explore(2,3,"cap")],counter:checkCounter(regexSource)};
if(results.host[0].violation||results.host.slice(1).some(x=>!x.violation))throw Error("calibration failed");
console.log(JSON.stringify(results,null,2));
