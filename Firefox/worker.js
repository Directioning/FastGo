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

