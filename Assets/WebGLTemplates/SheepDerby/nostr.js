// 結果の共有（Nostr）。NIP-07 の拡張機能で署名し、kind:1 をリレーへ送る。
// 秘密鍵には触れない。送るのは、本人が「投稿する」を押したときだけ。
(() => {
  // nostter が日本語の環境で使う既定のリレーと同じ
  const DEFAULTS = [
    "wss://nos.lol/", "wss://relay.damus.io/", "wss://relay.primal.net/", "wss://relay.ditto.pub/", "wss://relay.nostrcheck.me/",
    "wss://relay-jp.nostr.wirednet.jp/", "wss://yabu.me/", "wss://r.kojira.io/",
  ];
  const KEY = "SheepDerby.relays", WAIT = 8000;
  let me = null;

  // ---- リレーの一覧 ----

  /** 1行に1つ書かれた URL を整える。読めない行は bad に入れる。 */
  function parseRelays(text) {
    const urls = [], bad = [];
    for (const line of text.split(/\s+/).filter(Boolean)) {
      try {
        const url = new URL(line), local = ["localhost", "127.0.0.1"].includes(url.hostname);
        if (url.protocol !== "wss:" && !(url.protocol === "ws:" && local)) throw 0;
        if (!urls.includes(url.href)) urls.push(url.href);
      } catch { bad.push(line); }
    }
    return { urls, bad };
  }

  function relays() {
    try {
      const saved = JSON.parse(localStorage.getItem(KEY));
      if (Array.isArray(saved) && saved.length) return saved;
    } catch { }
    return DEFAULTS;
  }

  // ---- 投稿 ----

  /** 本文の #ハッシュタグ と URL を、検索に使われるタグにする。 */
  function makeEvent(content) {
    const tags = [...new Set([...content.matchAll(/(?<=^|\s)#([\p{L}\p{N}_]+)/gu)].map(x => x[1].toLowerCase()))].map(x => ["t", x]);
    for (const url of new Set(content.match(/https:\/\/[^\s]+/g) ?? [])) tags.push(["r", url]);
    return { kind: 1, created_at: Math.floor(Date.now() / 1000), tags, content };
  }

  async function login() {
    if (!window.nostr) throw new Error("NIP-07 に対応した拡張機能（nos2x、Alby など）が見つかりません。スマホでは、対応したブラウザで開いてください。");
    const key = await window.nostr.getPublicKey();
    if (!/^[0-9a-f]{64}$/.test(key)) throw new Error("公開鍵を受け取れませんでした");
    return me = key;
  }

  /** 1つのリレーへ送り、受け取ったという返事を待つ。 */
  function send(url, event) {
    return new Promise(done => {
      let socket;
      const end = error => { clearTimeout(timer); try { socket?.close(); } catch { } done({ url, error }); };
      const timer = setTimeout(() => end("返事がありません"), WAIT);
      try { socket = new WebSocket(url); } catch { end("つながりません"); return; }
      socket.onopen = () => socket.send(JSON.stringify(["EVENT", event]));
      socket.onerror = () => end("つながりません");
      socket.onclose = () => end("切断されました");
      socket.onmessage = e => {
        let m;
        try { m = JSON.parse(e.data); } catch { return; }
        if (Array.isArray(m) && m[0] === "OK" && m[1] === event.id) end(m[2] ? null : String(m[3] || "断られました").slice(0, 120));
      };
    });
  }

  async function post(content) {
    const plain = makeEvent(content), event = await window.nostr.signEvent(plain);
    if (!event?.id || !event.sig || event.pubkey !== me || event.content !== content || event.kind !== 1) throw new Error("署名を確かめられませんでした。ログインし直してください");
    return Promise.all(relays().map(url => send(url, event)));
  }

  // ---- bech32（npub の表示） ----

  function npub(hex) {
    const chars = "qpzry9x8gf2tvdw0s3jn54khce6mua7l", prefix = [3, 3, 3, 3, 0, 14, 16, 21, 2], data = [];
    let bits = 0, value = 0;
    for (const byte of hex.match(/../g).map(x => parseInt(x, 16))) {
      value = (value << 8 | byte) & 0xfff; bits += 8;
      while (bits >= 5) { bits -= 5; data.push(value >> bits & 31); }
    }
    if (bits) data.push(value << 5 - bits & 31);
    let sum = 1;
    for (const x of [...prefix, ...data, 0, 0, 0, 0, 0, 0]) {
      const top = sum >>> 25;
      sum = (sum & 0x1ffffff) << 5 ^ x;
      [0x3b6a57b2, 0x26508e6d, 0x1ea119fa, 0x3d4233dd, 0x2a1462b3].forEach((g, i) => { if (top >> i & 1) sum ^= g; });
    }
    sum ^= 1;
    for (let i = 0; i < 6; i++) data.push(sum >>> 5 * (5 - i) & 31);
    return "npub1" + data.map(x => chars[x]).join("");
  }

  // ---- 画面 ----

  const make = (tag, props = {}, ...children) => {
    const e = Object.assign(document.createElement(tag), props);
    e.append(...children);
    return e;
  };

  function dialog(title, ...body) {
    document.querySelector("dialog.nostr")?.remove();
    const d = make("dialog", { className: "nostr" }, make("h2", { textContent: title }), ...body);
    for (const x of ["keydown", "keyup", "keypress"]) d.addEventListener(x, e => e.stopPropagation()); // 打った字でゲームが動かないようにする
    d.addEventListener("close", () => { d.remove(); document.getElementById("unity-canvas")?.focus(); });
    document.body.append(d);
    d.showModal();
    return d;
  }

  function openShare(text) {
    const who = make("p"), status = make("p", { className: "status" }), list = make("ul");
    const area = make("textarea", { value: text, rows: 6 });
    area.setAttribute("aria-label", "投稿する文");
    const enter = make("button", { textContent: "NIP-07 でログイン" });
    const go = make("button", { textContent: "投稿する" });
    const edit = make("button", { textContent: "リレー", className: "sub" });
    const close = make("button", { textContent: "閉じる", className: "sub" });
    const d = dialog("結果を Nostr で共有", who, area, status, list, make("div", { className: "row" }, enter, go, edit, close));
    const show = () => {
      who.textContent = me ? `${npub(me).slice(0, 14)}… として、${relays().length}個のリレーへ投稿します` : "ログインすると投稿できます。秘密鍵はこのページに渡りません";
      [enter.hidden, go.hidden] = [!!me, !me];
    };
    show();
    enter.onclick = async () => {
      enter.disabled = true;
      status.textContent = "拡張機能の確認を待っています…";
      try { await login(); status.textContent = ""; } catch (e) { status.textContent = e?.message || "ログインできませんでした"; }
      enter.disabled = false;
      show();
    };
    go.onclick = async () => {
      if (!area.value.trim()) { status.textContent = "本文が空です"; return; }
      go.disabled = area.disabled = edit.disabled = true;
      list.replaceChildren();
      status.textContent = "投稿しています…";
      let sent = false;
      try {
        const results = await post(area.value), good = results.filter(x => !x.error).length;
        sent = good > 0;
        status.textContent = sent ? `投稿しました（${results.length}個中 ${good}個のリレーが受け取りました）` : "どのリレーも受け取りませんでした";
        list.replaceChildren(...results.filter(x => x.error).map(x => make("li", { textContent: `${x.url} … ${x.error}` })));
      } catch (e) { status.textContent = e?.message || "投稿できませんでした"; }
      go.hidden = sent; // 同じ結果を続けて投稿しないようにする
      go.disabled = area.disabled = edit.disabled = false;
    };
    edit.onclick = () => openRelays(() => openShare(area.value));
    close.onclick = () => d.close();
  }

  function openRelays(back) {
    const area = make("textarea", { value: relays().join("\n"), rows: 8, spellcheck: false });
    area.setAttribute("aria-label", "リレーの URL");
    const status = make("p", { className: "status" });
    const save = make("button", { textContent: "保存" });
    const reset = make("button", { textContent: "初期値にもどす", className: "sub" });
    const close = make("button", { textContent: "やめる", className: "sub" });
    const d = dialog("Nostr のリレー", make("p", { textContent: "結果を送る先です。1行に1つ、wss:// から書いてください" }), area, status, make("div", { className: "row" }, save, reset, close));
    const leave = () => { d.close(); back?.(); };
    save.onclick = () => {
      const { urls, bad } = parseRelays(area.value);
      if (bad.length) { status.textContent = `読めない行があります: ${bad[0]}`; return; }
      if (!urls.length) { status.textContent = "1つ以上書いてください"; return; }
      try { localStorage.setItem(KEY, JSON.stringify(urls)); } catch { status.textContent = "保存できませんでした"; return; }
      leave();
    };
    reset.onclick = () => { area.value = DEFAULTS.join("\n"); };
    close.onclick = leave;
  }

  window.sheepNostr = { openShare, openRelays: () => openRelays(), parseRelays, makeEvent, npub, relays };
})();
