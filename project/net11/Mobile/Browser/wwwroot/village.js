const openSave = new Promise((resolve,reject) => {
  const request = indexedDB.open("nwr-midgard-v1",1);
  request.onupgradeneeded = () => request.result.createObjectStore("slots");
  request.onerror = () => reject(request.error);
  request.onsuccess = () => resolve(request.result);
});
// Bind this tab to the first checkpoint it read. Both slots share a
// revision so an old tab cannot replace even a newly created manual save.
let revision;
window.village = {
  language() { return document.documentElement.lang; },
  async setLanguage(language) {
    const db = await openSave;
    return new Promise((resolve, reject) => {
      const request = db.transaction("slots").objectStore("slots").get("revision");
      request.onerror = () => reject(request.error);
      request.onsuccess = () => {
        if ((request.result ?? 0) !== revision) return resolve(false);
        try {
          localStorage.setItem(languageKey, language);
          document.documentElement.lang = language;
          resolve(true);
        } catch (error) { reject(error); }
      };
    });
  },
  downloadReport(text) {
    window.village.downloadFile(text, "midgard-report.txt", "text/plain;charset=utf-8");
  },
  async downloadManual() {
    const bytes = await window.village.load("manual");
    if (!bytes) throw new Error("Manual save missing");
    window.village.downloadFile(bytes, "midgard-manual.zip", "application/zip");
  },
  downloadFile(payload, filename, type) {
    const link = document.createElement("a");
    const url = URL.createObjectURL(new Blob([payload], {type}));
    try {
      link.href = url;
      link.download = filename;
      document.body.append(link);
      link.click();
    } finally {
      link.remove();
      // Let the browser begin reading the Blob before releasing its URL.
      setTimeout(() => URL.revokeObjectURL(url), 60000);
    }
  },
  async hasManual() { return !!(await window.village.load("manual")); },
  async load(slot = "current") {
    const db = await openSave;
    return new Promise((resolve,reject) => {
      const slots = db.transaction("slots").objectStore("slots");
      if (revision === undefined && slot === "current") {
        const version = slots.get("revision");
        version.onsuccess = () => { revision = version.result ?? 0; };
      }
      const get = slots.get(slot);
      get.onsuccess = () => resolve(get.result ?? null);
      get.onerror = () => reject(get.error);
    });
  },
  async store(bytes, slot = "current") {
    const db = await openSave;
    return new Promise((resolve,reject) => {
      const tx = db.transaction("slots","readwrite");
      const slots = tx.objectStore("slots");
      const version = slots.get("revision");
      const expected = revision;
      tx.oncomplete = () => { revision = expected + 1; resolve(); };
      tx.onabort = () => reject(tx.error);
      version.onsuccess = () => {
        if ((version.result ?? 0) !== expected) {
          reject(new Error("Another tab saved this game. Reload to resume its progress."));
          tx.abort();
          return;
        }
        slots.put(bytes,slot);
        slots.put(expected + 1,"revision");
      };
    });
  },
  hidden() { return document.hidden; },
  measure(owner) {
    const canvas = document.getElementById("field");
    if (this.observed !== canvas) {
      this.resize?.disconnect();
      this.observed = canvas;
      this.resize = new ResizeObserver(() => owner.invokeMethodAsync("ResizeMap"));
      this.resize.observe(canvas);
    }
    const {width, height} = canvas.getBoundingClientRect();
    const size = width > 760 ? 38 : 42;
    return [Math.round(width / size), Math.round(height / (size * 30/32))];
  },
  tileAt(clientX, clientY) {
    const canvas = document.getElementById("field");
    const box = canvas.getBoundingClientRect();
    // object-fit: contain centers the map, leaving margins on short screens.
    const scale = Math.min(box.width / canvas.width, box.height / canvas.height);
    if (!scale) return null;
    const x = (clientX - box.left - box.width / 2) / (canvas.width * scale) + 0.5;
    const y = (clientY - box.top - box.height / 2) / (canvas.height * scale) + 0.5;
    if (x < 0 || x >= 1 || y < 0 || y >= 1) return null;
    return [Math.floor(x * canvas.width / 32), Math.floor(y * canvas.height / 30)];
  },
  draw(bytes, id = "field", width, height) {
    const canvas = document.getElementById(id);
    if (!canvas) return;
    if (width && canvas.width !== width) canvas.width = width;
    if (height && canvas.height !== height) canvas.height = height;
    // WebAssembly stores the shared ARGB integers in little-endian order.
    const rgba = new Uint8ClampedArray(bytes.buffer, bytes.byteOffset, bytes.byteLength);
    for (let i = 0; i < rgba.length; i += 4) {
      const blue = rgba[i];
      rgba[i] = rgba[i+2];
      rgba[i+2] = blue;
    }
    canvas.getContext("2d").putImageData(new ImageData(rgba, canvas.width, canvas.height), 0, 0);
  }
};
