(async()=>{
const box=document.querySelector('#take');
box.checked=!!(await chrome.storage.local.get('take')).take;
box.onchange=()=>chrome.storage.local.set({take:box.checked});
const [tab]=await chrome.tabs.query({active:true,currentWindow:true});
const media=(await chrome.storage.session.get(String(tab.id)))[tab.id]||[];
for(const [i,url] of [tab.url,...media].entries()){
 if(!/^https?:/.test(url))continue;
 const b=document.createElement('button');b.title=url;
 b.textContent=i?(new URL(url).pathname.split('/').pop()||url):"解析当前网页 · 最佳画质";
 b.onclick=async()=>{
 if(b.dataset.copy){await navigator.clipboard.writeText('FastBoxVideo:'+url);b.textContent='已复制，切回 FastGo';return}
 b.disabled=true;b.textContent='正在发送…';
 try{let r=await chrome.runtime.sendNativeMessage("com.fastbox.desktop",{kind:'video',url,page:tab.url});
 if(!r?.ok)throw Error();b.textContent='已加入 FastGo 队列'}
 catch{b.dataset.copy='yes';b.textContent='连接失败，再点一次复制链接';b.disabled=false}
 };
 document.body.append(b)
}
})()

