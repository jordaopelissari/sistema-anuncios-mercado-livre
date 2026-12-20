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

    var settled = false;
    function enable() {
      if (submit) submit.disabled = false;
    }
    function failOpen() {
      if (settled) return;
      settled = true;
      container.remove();
      enable();
    }
    if (submit) submit.disabled = true;
    window.setTimeout(failOpen, 15000);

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
        window.turnstile.render(container, {
          sitekey: SITE_KEY,
          action: action,
          theme: document.documentElement.getAttribute("data-farolml-theme") ===
            "claro"
            ? "light"
            : "dark",
          language: "pt-BR",
          size: "flexible",
          callback: function () {
            settled = true;
            enable();
          },
          "expired-callback": function () {
            if (submit) submit.disabled = true;
          },
          "error-callback": function () {
            failOpen();
          },
        });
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
