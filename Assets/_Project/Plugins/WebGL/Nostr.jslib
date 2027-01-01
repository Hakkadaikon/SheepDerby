// Web.cs から、ページ側の nostr.js を呼ぶ
mergeInto(LibraryManager.library, {
  SheepNostrShare: function (text) { window.sheepNostr.openShare(UTF8ToString(text)); },
  SheepNostrRelays: function () { window.sheepNostr.openRelays(); },
});
