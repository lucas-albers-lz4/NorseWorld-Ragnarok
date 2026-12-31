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
  downloadReport(text) {
    const link = document.createElement("a");
    const url = URL.createObjectURL(new Blob([text], {type:"text/plain;charset=utf-8"}));
    try {
      link.href = url;
      link.download = "midgard-report.txt";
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
  draw(bytes, id = "field") {
    const canvas = document.getElementById(id);
    if (!canvas) return;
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
