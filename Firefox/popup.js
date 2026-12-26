(async()=>{let [t]=await chrome.tabs.query({active:true,currentWindow:true});
for(let [i,u] of [t.url,...((await chrome.storage.session.get(String(t.id)))[t.id]||[])].entries()){
if(!/^https?:/.test(u))continue;
let b=document.createElement("button");b.title=u;b.textContent=i?String(new URL(u).pathname.split('/').pop()||u):"解析当前网页 · 最佳画质";
b.onclick=async()=>{await navigator.clipboard.writeText("FastBoxVideo:"+u);b.textContent="已复制，切换到 FastGo"};document.body.append(b)}})()

