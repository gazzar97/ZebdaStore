// A05 new-order tone (docs/09 A05): a short beep made with the Web Audio API (no audio file, no CDN) and the
// «تنبيه صوتي للطلبات الجديدة» switch kept for the browser session (sessionStorage, off by default).
(function () {
  "use strict";

  var storageKey = "zebda.orderAlert";
  var context = null;

  window.zebdaOrderAlert = {
    isEnabled: function () {
      try {
        return window.sessionStorage.getItem(storageKey) === "on";
      } catch (e) {
        return false;
      }
    },

    setEnabled: function (enabled) {
      try {
        if (enabled) {
          window.sessionStorage.setItem(storageKey, "on");
        } else {
          window.sessionStorage.removeItem(storageKey);
        }
      } catch (e) {
        // Storage unavailable (private mode): the switch only lasts for this page.
      }
    },

    beep: function () {
      var AudioContextType = window.AudioContext || window.webkitAudioContext;
      if (!AudioContextType) {
        return;
      }

      context = context || new AudioContextType();
      var oscillator = context.createOscillator();
      var gain = context.createGain();
      oscillator.type = "sine";
      oscillator.frequency.value = 880;
      gain.gain.setValueAtTime(0.2, context.currentTime);
      gain.gain.exponentialRampToValueAtTime(0.001, context.currentTime + 0.4);
      oscillator.connect(gain);
      gain.connect(context.destination);
      oscillator.start();
      oscillator.stop(context.currentTime + 0.4);
    }
  };
})();
