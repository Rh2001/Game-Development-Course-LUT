// Saves for web builds, kept in the browser's localStorage, which is written at once and keeps the same name
// across uploads (Unity's own file storage is named after the page's address, which itch.io changes with every upload).
mergeInto(LibraryManager.library, {
  BrowserStorage_Get: function (key) {
    var value = null;
    try { value = window.localStorage.getItem(UTF8ToString(key)); } catch (e) {}
    if (value === null) return 0;
    var size = lengthBytesUTF8(value) + 1;
    var buffer = _malloc(size);
    stringToUTF8(value, buffer, size);
    return buffer;
  },

  BrowserStorage_Set: function (key, value) {
    try {
      window.localStorage.setItem(UTF8ToString(key), UTF8ToString(value));
      return 1;
    } catch (e) {
      console.error("Saving failed: " + e);
      return 0;
    }
  },

  BrowserStorage_Remove: function (key) {
    try { window.localStorage.removeItem(UTF8ToString(key)); } catch (e) {}
  }
});
