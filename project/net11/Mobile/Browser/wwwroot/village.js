const openSave = new Promise((resolve,reject) => {
  const request = indexedDB.open("nwr-midgard-v1",1);
  request.onupgradeneeded = () => request.result.createObjectStore("slots");
  request.onerror = () => reject(request.error);
  request.onsuccess = () => resolve(request.result);
});
window.village = {
  async load() {
    const db = await openSave;
    return new Promise((resolve,reject) => {
      const get = db.transaction("slots").objectStore("slots").get("current");
      get.onsuccess = () => resolve(get.result ?? null);
      get.onerror = () => reject(get.error);
    });
  },
  async store(bytes) {
    const db = await openSave;
    return new Promise((resolve,reject) => {
      const tx = db.transaction("slots","readwrite");
      tx.oncomplete = () => resolve();
      tx.onabort = () => reject(tx.error);
      tx.objectStore("slots").put(bytes,"current");
    });
  },
  draw(rows) {
    const c = document.getElementById("field").getContext("2d");
    const palette = {" ":"#0c171a","▲":"#434c5c","×":"#5e413a","#":"#556466","≈":"#2d6987","·":"#735940","+":"#945c37","/":"#846842"};
    rows.forEach((row,y) => [...row].forEach((ch,x) => {
      c.save(); c.translate(x*60,y*60);
      const box = (color,a,b,w,h) => { c.fillStyle=color;c.fillRect(a,b,w,h); };
      box("#101d20",0,0,60,60);
      box(palette[ch] || "#264c41",1,1,58,58);
      if (ch === "#") {
        box("#87908c",1,1,58,7);box("#313f42",1,29,58,4);box("#313f42",28,31,4,28);
      } else if (ch === "=") {
        for (const offset of [12,39]) {
          box("#d7a66a",offset,6,9,48);
          box("#d7a66a",0,offset,60,9);
        }
      } else if (ch === "@" || ch === "N") {
        const gold = ch === "@" ? "#ffd084" : "#acd4d9";
        box("#0e252a",10,45,40,8);box(gold,16,23,28,23);box(gold,21,9,18,14);
        box("#172329",20,15,20,5);box("#172329",23,31,14,5);
        if(ch === "@"){box(gold,12,6,6,11);box(gold,42,6,6,11);box(gold,15,12,29,4);}
      } else if (ch !== " ") {
        c.font="bold 36px monospace";c.fillStyle=ch==="."?"#537666":"#dbd4ac";c.textAlign="center";
        c.fillText(ch,30,39);
      }
      c.restore();
    }));
  }
};
