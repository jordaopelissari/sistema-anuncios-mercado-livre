(function () {
  var CAPTCHA_AFTER_FAILURES = 4;
  var SITE_KEY = "0x4AAAAAAG2cIkEhx7wn7VPU";
  var HOSTS = ["auth.farolml.com.br", "farolml.com.br", "www.farolml.com.br"];
  if (HOSTS.indexOf(window.location.hostname) === -1) return;

  var ACTIONS = {
    "kc-form-login": "login",
    "kc-reset-password-form": "reset-password",
    "kc-register-form": "register",
  };

  function failureKey(username) {
    return "farolml-login-failures:" + username.trim().toLowerCase();
  }

  function failureCount(username) {
    if (!username || !username.trim()) return 0;
    try {
      return parseInt(window.sessionStorage.getItem(failureKey(username)) || "0", 10) || 0;
    } catch (e) {
      return 0;
    }
  }

  function recordFailure(username, minimum) {
    if (!username || !username.trim()) return minimum;
    var count = Math.max(failureCount(username) + 1, minimum);
    try {
      window.sessionStorage.setItem(failureKey(username), String(count));
    } catch (e) {}
    return count;
  }

  function init() {
    var form = null;
    var action = null;
    for (var id in ACTIONS) {
      form = document.getElementById(id);
      if (form) {
        action = ACTIONS[id];
        break;
      }
    }
    if (!form) return;

    var usernameInput = form.querySelector('input[name="username"]');
    var username = usernameInput ? usernameInput.value : "";
    var pageText = document.body ? document.body.textContent || "" : "";
    var verificationError =
      pageText.indexOf("verificação de segurança") !== -1;
    var credentialError =
      pageText.indexOf("Usuário ou senha inválidos") !== -1 ||
      pageText.indexOf("Invalid username or password") !== -1;
    var failures = failureCount(username);
    if (action === "login" && verificationError) {
      failures = recordFailure(username, CAPTCHA_AFTER_FAILURES);
    } else if (action === "login" && credentialError) {
      failures = recordFailure(username, 0);
    }
    var shown = false;
    function showWidget() {
      if (shown) return;
      shown = true;
      renderWidget();
    }
    if (action === "login" && usernameInput) {
      usernameInput.addEventListener("input", function () {
        if (failureCount(usernameInput.value) >= CAPTCHA_AFTER_FAILURES) {
          showWidget();
        }
      });
    }
    if (action !== "login" || failures >= CAPTCHA_AFTER_FAILURES) {
      showWidget();
    }
    return;

    function renderWidget() {
      var submit = form.querySelector(
        'input[type="submit"], button[type="submit"]',
      );
      var container = document.createElement("div");
      container.className = "mpia-turnstile";
      container.setAttribute("role", "group");
      container.setAttribute("aria-label", "Verificação de segurança");
      var buttons = document.getElementById("kc-form-buttons");
      if (buttons && buttons.parentNode === form) {
        form.insertBefore(container, buttons);
      } else if (submit && submit.parentNode) {
        submit.parentNode.insertBefore(container, submit);
      } else {
        form.appendChild(container);
      }

      var closed = false;
      var hasToken = false;
      var widgetId = null;
      var currentSize = null;
      var resizeTimer = null;
      var failTimer = null;

      function enable() {
        if (submit) submit.disabled = false;
      }
      function disable() {
        if (submit) submit.disabled = true;
      }
      function clearFailTimer() {
        if (failTimer) window.clearTimeout(failTimer);
        failTimer = null;
      }
      function failOpen() {
        if (closed) return;
        if (hasToken) {
          disable();
          return;
        }
        closed = true;
        clearFailTimer();
        window.removeEventListener("resize", onResize);
        container.remove();
        enable();
      }
      function widgetSize() {
        return container.clientWidth < 300 ? "compact" : "flexible";
      }
      function keepVisible() {
        window.setTimeout(function () {
          if (closed || !container.isConnected) return;
          var rect = container.getBoundingClientRect();
          var submitRect = submit ? submit.getBoundingClientRect() : rect;
          var bottom = Math.max(rect.bottom, submitRect.bottom);
          if (rect.top < 0) {
            container.scrollIntoView({ block: "nearest" });
          } else if (bottom > window.innerHeight) {
            window.scrollBy(0, bottom - window.innerHeight + 16);
          }
        }, 50);
      }
      function render() {
        var size = widgetSize();
        if (widgetId !== null && size === currentSize) return;
        if (widgetId !== null && window.turnstile.remove) {
          try {
            window.turnstile.remove(widgetId);
          } catch (e) {}
        }
        widgetId = null;
        hasToken = false;
        currentSize = size;
        container.classList.toggle(
          "mpia-turnstile-compact",
          size === "compact",
        );
        disable();
        clearFailTimer();
        failTimer = window.setTimeout(failOpen, 15000);
        widgetId = window.turnstile.render(container, {
          sitekey: SITE_KEY,
          action: action,
          theme:
            document.documentElement.getAttribute("data-farolml-theme") ===
            "claro"
              ? "light"
              : "dark",
          language: "pt-BR",
          size: size,
          callback: function () {
            hasToken = true;
            clearFailTimer();
            enable();
          },
          "expired-callback": function () {
            hasToken = false;
            disable();
          },
          "error-callback": failOpen,
        });
        keepVisible();
      }
      function onResize() {
        if (closed || !window.turnstile) return;
        window.clearTimeout(resizeTimer);
        resizeTimer = window.setTimeout(function () {
          try {
            render();
          } catch (e) {
            failOpen();
          }
        }, 250);
      }

      disable();
      failTimer = window.setTimeout(failOpen, 15000);
      window.addEventListener("resize", onResize);

      var script = document.createElement("script");
      script.src =
        "https://challenges.cloudflare.com/turnstile/v0/api.js?render=explicit";
      script.async = true;
      script.defer = true;
      script.onerror = failOpen;
      script.onload = function () {
        if (!window.turnstile) {
          failOpen();
          return;
        }
        try {
          render();
        } catch (e) {
          failOpen();
        }
      };
      document.head.appendChild(script);
    }
  }

  if (document.readyState === "loading") {
    document.addEventListener("DOMContentLoaded", init);
  } else {
    init();
  }
})();
