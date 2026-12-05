// Keeps Shattered Static on the headset so it plays with no internet.
// The page itself is always fetched fresh when online (so updates show up straight away);
// the saved copy is used only when there's no connection. Other files are served from the saved copy.
const CACHE='shattered-v15';
const FILES=['./','./index.html','./three.min.js','./manifest.webmanifest','./icon-192.png','./icon-512.png'];
self.addEventListener('install',e=>{e.waitUntil(caches.open(CACHE).then(c=>c.addAll(FILES)).catch(()=>{}).then(()=>self.skipWaiting()));});
self.addEventListener('activate',e=>{e.waitUntil(caches.keys().then(ks=>Promise.all(ks.filter(k=>k!==CACHE).map(k=>caches.delete(k)))).then(()=>self.clients.claim()));});
self.addEventListener('fetch',e=>{const r=e.request;if(r.method!=='GET'||new URL(r.url).origin!==location.origin)return;
  const page=r.mode==='navigate'||/\/(index\.html)?$/.test(new URL(r.url).pathname);
  e.respondWith(caches.open(CACHE).then(async c=>{
    if(page){try{const res=await fetch(r);if(res&&res.ok)c.put('./index.html',res.clone());return res;}catch(_){return (await c.match('./index.html'))||Response.error();}}
    const hit=await c.match(r,{ignoreSearch:true});if(hit)return hit;
    try{const res=await fetch(r);if(res&&res.ok)c.put(r,res.clone());return res;}catch(_){return Response.error();}}));});
