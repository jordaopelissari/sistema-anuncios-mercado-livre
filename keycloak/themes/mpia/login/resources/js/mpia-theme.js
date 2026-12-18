(function () {
  var KEY = "farolml_theme";
  function valid(value) {
    return value === "claro" || value === "escuro" ? value : null;
  }
  function fromCookie() {
    var match = document.cookie.match(
      new RegExp("(?:^|;\\s*)" + KEY + "=(claro|escuro)"),
    );
    return match ? match[1] : null;
  }
  var theme = null;
  try {
    theme = valid(new URLSearchParams(window.location.search).get(KEY));
  } catch (e) {

  }
  if (!theme) theme = fromCookie();
  if (!theme) {
    try {
      theme = valid(window.localStorage.getItem(KEY));
    } catch (e) {

    }
  }
  if (!theme) theme = "escuro";
  document.documentElement.setAttribute("data-farolml-theme", theme);
  try {
    document.cookie =
      KEY + "=" + theme + "; path=/; max-age=31536000; SameSite=Lax";
    window.localStorage.setItem(KEY, theme);
  } catch (e) {

  }

  try {
    var script = document.currentScript;
    if (script && script.src) {
      var logo = script.src.replace(/\/js\/[^/]+$/, "/img/logo.svg");
      var link = document.querySelector('link[rel~="icon"]');
      if (!link) {
        link = document.createElement("link");
        link.rel = "icon";
        document.head.appendChild(link);
      }
      link.type = "image/svg+xml";
      link.href = logo;
    }
  } catch (e) {

  }
})();

(function () {
  try {
    if (window.matchMedia("(prefers-reduced-motion: reduce)").matches) return;
    var SIZE = 64;
    var canvas = document.createElement("canvas");
    canvas.width = SIZE;
    canvas.height = SIZE;
    var ctx = canvas.getContext("2d");
    if (!ctx || typeof ctx.roundRect !== "function") return;
    var link = document.querySelector('link[rel~="icon"]');
    if (!link) {
      link = document.createElement("link");
      link.rel = "icon";
      document.head.appendChild(link);
    }
    function poly(points, fill) {
      ctx.beginPath();
      points.forEach(function (pt, i) {
        if (i === 0) ctx.moveTo(pt[0], pt[1]);
        else ctx.lineTo(pt[0], pt[1]);
      });
      ctx.closePath();
      ctx.fillStyle = fill;
      ctx.fill();
    }
    function draw(angle) {
      ctx.clearRect(0, 0, SIZE, SIZE);
      ctx.save();
      ctx.scale(SIZE / 96, SIZE / 96);
      ctx.beginPath();
      ctx.roundRect(0, 0, 96, 96, 20);
      ctx.fillStyle = "#ffcc00";
      ctx.fill();
      ctx.clip();
      ctx.save();
      ctx.translate(48, 30);
      ctx.rotate(angle);
      [0, Math.PI].forEach(function (flip) {
        ctx.save();
        ctx.rotate(flip);
        var beam = ctx.createLinearGradient(0, 0, 48, 0);
        beam.addColorStop(0, "rgba(255,255,255,0.85)");
        beam.addColorStop(1, "rgba(255,255,255,0)");
        ctx.beginPath();
        ctx.moveTo(0, 0);
        ctx.lineTo(48, -16);
        ctx.lineTo(48, 16);
        ctx.closePath();
        ctx.fillStyle = beam;
        ctx.globalAlpha = 0.55;
        ctx.fill();
        ctx.restore();
      });
      ctx.restore();
      ctx.globalAlpha = 1;
      var glow = ctx.createRadialGradient(48, 30, 0, 48, 30, 16);
      glow.addColorStop(0, "rgba(255,255,255,0.9)");
      glow.addColorStop(1, "rgba(255,255,255,0)");
      ctx.beginPath();
      ctx.arc(48, 30, 16, 0, Math.PI * 2);
      ctx.fillStyle = glow;
      ctx.fill();
      var ink = "#1a1a1e";
      poly([[4, 88], [30, 66], [44, 78], [58, 64], [92, 88]], ink);
      poly([[37, 88], [42, 38], [54, 38], [59, 88]], ink);
      poly([[39.6, 64], [56.4, 64], [57.4, 75], [38.6, 75]], "#ffcc00");
      ctx.beginPath();
      ctx.roundRect(37, 21, 22, 17, 3);
      ctx.fillStyle = ink;
      ctx.fill();
      poly([[33, 23], [48, 8], [63, 23]], ink);
      ctx.beginPath();
      ctx.arc(48, 29.5, 6.5, 0, Math.PI * 2);
      ctx.fillStyle = "#ffcc00";
      ctx.fill();
      ctx.restore();
    }
    var started = Date.now();
    var timer = null;
    function tick() {
      var angle = (((Date.now() - started) % 9000) / 9000) * Math.PI * 2;
      draw(angle);
      link.type = "image/png";
      link.href = canvas.toDataURL("image/png");
    }
    function play() {
      if (timer !== null) return;
      tick();
      timer = window.setInterval(tick, 120);
    }
    function pause() {
      if (timer === null) return;
      window.clearInterval(timer);
      timer = null;
    }
    document.addEventListener("visibilitychange", function () {
      if (document.hidden) pause();
      else play();
    });
    if (!document.hidden) play();
  } catch (e) {

  }
})();
