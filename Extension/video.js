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
b.onclick=async e=>{
 if(!e.isTrusted)return;
 e.preventDefault();e.stopPropagation();b.textContent="发送中…";
 try{if(!await chrome.runtime.sendMessage({action:'play'}))throw Error();
 b.textContent='已提交 FastGo'}catch{b.textContent='连接失败，请用扩展菜单'}
 setTimeout(()=>b.textContent='↓ FastGo',2200)
}

