(function () {
  if (!window.PublicKeyCredential || !navigator.credentials) return;
  var messages = {
    InvalidStateError: "Este aparelho já tem biometria cadastrada para esta conta. Volte ao painel: ela já está pronta para usar.",
    NotAllowedError: "A confirmação foi cancelada ou demorou demais. Toque em tentar de novo e confirme com Face ID, digital ou chave do aparelho.",
    NotSupportedError: "Este aparelho ou navegador não suporta este cadastro. Tente no Safari, Chrome ou Edge atualizado.",
    SecurityError: "O navegador bloqueou a biometria neste endereço. Abra o FarolML pelo endereço oficial e tente de novo.",
    AbortError: "O cadastro foi interrompido. Tente de novo.",
    ConstraintError: "Este aparelho não atende ao cadastro pedido. Tente outro aparelho ou use o autenticador."
  };
  function friendly(error) {
    var text = messages[error && error.name] || "Não deu para concluir agora. Tente de novo; se continuar, use e-mail e senha ou o autenticador.";
    return new Error(text);
  }
  ["create", "get"].forEach(function (method) {
    var original = navigator.credentials[method].bind(navigator.credentials);
    navigator.credentials[method] = function (options) {
      return original(options).catch(function (error) {
        throw friendly(error);
      });
    };
  });
})();
