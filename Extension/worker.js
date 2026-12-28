chrome.tabs.onRemoved.addListener(id=>chrome.storage.session.remove(String(id)));
chrome.tabs.onUpdated.addListener((id,c)=>{if(c.url||c.status==="loading")chrome.storage.session.remove(String(id))});
let chain=Promise.resolve();
chrome.webRequest.onHeadersReceived.addListener(d=>{
 if(d.tabId<0||d.statusCode>=300)return;
 let type=d.responseHeaders.find(h=>h.name.toLowerCase()==="content-type")?.value||"";
 if(!/\.(mpd|m3u8|mp4|webm|mp3)(\?|$)/i.test(d.url)&&!/mpegurl|dash\+xml|video\/mp4|video\/webm|audio\/mpeg/i.test(type))return;
 let k=String(d.tabId);
 chain=chain.catch(()=>{}).then(async()=>{let a=(await chrome.storage.session.get(k))[k]||[];
 await chrome.storage.session.set({[k]:[...new Set([d.url,...a])].slice(0,60)})});
},{urls:["http://*/*","https://*/*"]},["responseHeaders"])

async function sendJob(kind,url,page){
 const link=new URL(url)
 if(!['https:','http:'].includes(link.protocol)||link.username||link.password||url.length>16000)return false
 try{return !!(await chrome.runtime.sendNativeMessage("com.fastbox.desktop",{kind,url,page}))?.ok}catch{return false}
}
chrome.runtime.onMessage.addListener((msg,sender,respond)=>{
 if(msg.action!=='play'||!sender.tab)return false;
 sendJob('video',sender.url,sender.tab.url).then(respond,()=>respond(false));return true
});
chrome.downloads.onCreated.addListener(async d=>{
 let paused=false;
 try{
 if(d.incognito||d.byExtensionId||d.state!=='in_progress'||d.paused||d.danger!=='safe'||!(await chrome.storage.local.get('take')).take)return;
 const u=new URL(d.finalUrl||d.url);
 if(!/^https?:$/.test(u.protocol)||!/\.(zip|7z|tar|gz|rar|pdf|iso|mp4|webm|mkv|mp3|flac|gguf|safetensors)$/i.test(u.pathname))return;
 if(u.username||u.password||u.protocol==='http:'&&u.hostname==='localhost')return;
 await chrome.downloads.pause(d.id);paused=true;
 // 优先发送重定向后的 finalUrl（签名/CDN 直链），原始 URL 作回退。
 // 桌面端协议只接收单个 url 字段，无需改协议；finalUrl 被拒或
 // 桌面端无响应时再试原始 URL，仍失败则恢复浏览器下载。
 const target=d.finalUrl||d.url;
 if(await sendJob('file',target,'')||(target!==d.url&&await sendJob('file',d.url,''))){
 await chrome.downloads.cancel(d.id);paused=false
 }
 }catch{}finally{if(paused)try{await chrome.downloads.resume(d.id)}catch{}}
})

