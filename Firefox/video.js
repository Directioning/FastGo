const b=document.createElement('button');
b.textContent='↓ FastGo';
b.style.cssText='position:fixed;display:none;z-index:2147483647;background:#235ecf;color:white;border:none;border-radius:7px;padding:10px;cursor:pointer;font:14px sans-serif';
document.documentElement.append(b);
document.addEventListener('pointermove',e=>{
 if(e.target===b)return;
 let v=[...document.querySelectorAll('video')].map(x=>x.getBoundingClientRect()).find(r=>e.clientX>=r.left&&e.clientX<=r.right&&e.clientY>=r.top&&e.clientY<=r.bottom);
 b.style.display=v?'block':'none';
 if(v){b.style.left=Math.max(0,v.right-130)+'px';b.style.top=Math.max(0,v.top+8)+'px'}
},true);
b.onclick=async e=>{if(!e.isTrusted)return;try{await navigator.clipboard.writeText('FastBoxVideo:'+location.href);b.textContent='已复制，切换到 FastGo'}catch{b.textContent='请使用扩展图标'}setTimeout(()=>b.textContent='↓ FastGo',2000)}

