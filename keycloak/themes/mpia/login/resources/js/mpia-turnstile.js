(function () {
  var SITE_KEY = "0x4AAAAAAG2cIkEhx7wn7VPU";
  var HOSTS = ["auth.farolml.com.br", "farolml.com.br", "www.farolml.com.br"];
  if (HOSTS.indexOf(window.location.hostname) === -1) return;

  var ACTIONS = {
    "kc-form-login": "login",
    "kc-reset-password-form": "reset-password",
    "kc-register-form": "register",
  };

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

  if (document.readyState === "loading") {
    document.addEventListener("DOMContentLoaded", init);
  } else {
    init();
  }
})();
