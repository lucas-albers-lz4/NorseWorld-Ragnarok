/* Manifest version: rt6Hz2wk */
importScripts("./service-worker-assets.js");
const key = "nwr-midgard-" + self.assetsManifest.version;
self.addEventListener("install", event => event.waitUntil((async () => {
  const cache = await caches.open(key);
  const files = self.assetsManifest.assets.filter(a => !a.url.endsWith("service-worker.js"));
  await cache.addAll(files.map(a => new Request(a.url,{integrity:a.hash,cache:"no-cache"})));
})()));
self.addEventListener("activate", event => event.waitUntil((async () => {
  for(const old of await caches.keys())
    if(old.startsWith("nwr-midgard-") && old !== key) await caches.delete(old);
  await self.clients.claim();
})()));
self.addEventListener("fetch", event => {
  if(event.request.method !== "GET" || !event.request.url.startsWith(self.registration.scope)) return;
  event.respondWith((async () => {
    const cache = await caches.open(key);
    const file = event.request.mode === "navigate" ? "index.html" : event.request;
    return await cache.match(file) || fetch(event.request);
  })());
});
