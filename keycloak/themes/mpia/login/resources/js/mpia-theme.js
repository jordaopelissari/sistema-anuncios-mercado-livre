/* FarolML login theme follows the site (Jordao, 2026-12-17).
 *
 * The front sends the person's sun/moon choice as the
 * `farolml_theme` query parameter (claro|escuro) on the
 * authorization URL. This script is declared in theme.properties
 * (`scripts=`), so Keycloak loads it in <head>, before the body
 * paints — no flash of the wrong theme.
 *
 * Keycloak drops unknown parameters as the flow moves (form post,
 * forgot-password, logout), so the choice is persisted in a cookie
 * (and localStorage) on the Keycloak domain and re-read on every
 * screen. No parameter and nothing saved: dark, the FarolML
 * identity default. */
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
    /* URLSearchParams unavailable — fall through to the cookie */
  }
  if (!theme) theme = fromCookie();
  if (!theme) {
    try {
      theme = valid(window.localStorage.getItem(KEY));
    } catch (e) {
      /* storage unavailable */
    }
  }
  if (!theme) theme = "escuro";
  document.documentElement.setAttribute("data-farolml-theme", theme);
  try {
    document.cookie =
      KEY + "=" + theme + "; path=/; max-age=31536000; SameSite=Lax";
    window.localStorage.setItem(KEY, theme);
  } catch (e) {
    /* persistence is best-effort; the parameter already applied */
  }
  /* Favicon = the FarolML logo (Jordao, 2026-12-17): the parent
   * template points at its own img/favicon.ico; swap the link to
   * this theme's img/logo.svg, resolved from this script's URL
   * (.../login/mpia/js/mpia-theme.js -> .../login/mpia/img/). */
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
    /* favicon swap is best-effort */
  }
})();
