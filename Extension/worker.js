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
// 判断一个 URL 是否像可接管的下载文件。原始 URL 与重定向后的
// finalUrl 分别判断、任一命中即接管：原始 a.zip 跳转到无扩展名
// 签名路径时，旧版只看 finalUrl 会漏接管；反过来原始地址无扩展名、
// 最终落到 file.zip 时也要能接管。
function safeUrl(raw){
 try{
  const u=new URL(raw);
  if(!/^https?:$/.test(u.protocol))return false;
  if(u.username||u.password)return false;
  if(u.protocol==='http:'&&u.hostname==='localhost')return false;
  return true;
 }catch{return false}
}
function downloadable(raw){
 if(!safeUrl(raw))return false;
 return /\.(zip|7z|tar|gz|rar|pdf|iso|mp4|webm|mkv|mp3|flac|gguf|safetensors)$/i.test(new URL(raw).pathname);
}
chrome.downloads.onCreated.addListener(async d=>{
 let paused=false;
 try{
 if(d.incognito||d.byExtensionId||d.state!=='in_progress'||d.paused||d.danger!=='safe'||!(await chrome.storage.local.get('take')).take)return;
 // 候选顺序：优先 finalUrl（签名/CDN 直链），原始 URL 回退；
 // 两个都不像可下载文件则不接管。
 const urls=[...new Set([d.finalUrl,d.url].filter(Boolean))];
 if(!urls.some(downloadable))return;
 // 任一命中即接管，发送仍优先 finalUrl（哪怕它本身无扩展名，
 // 它是签名直链），原始 URL 作回退；不安全的候选单独剔除。
 const candidates=urls.filter(safeUrl);
 if(!candidates.length)return;
 await chrome.downloads.pause(d.id);paused=true;
 // 回退能力边界：sendJob 只确认桌面端是否收到并接受提交
 // （native message 回 ok）。桌面端接收后若在下载阶段拒绝
 // （如链接过期、空间不足），协议没有拒绝回执，扩展无从得知，
 // 此时浏览器下载已被取消、无法自动回退，只能由用户在
 // FastGo 里重试或重新下载。不要把这里的回退理解为全程兜底。
 for(const target of candidates){
  if(await sendJob('file',target,'')){
   await chrome.downloads.cancel(d.id);paused=false;
   return;
  }
 }
 }catch{}finally{if(paused)try{await chrome.downloads.resume(d.id)}catch{}}
})
