try {
  document.documentElement.dataset.appearance =
    localStorage.getItem("farolml-appearance") === "branco"
      ? "branco"
      : "preto";
} catch (e) {
  document.documentElement.dataset.appearance = "preto";
}
