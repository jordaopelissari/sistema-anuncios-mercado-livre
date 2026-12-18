// Saved theme (sun/moon toggle) before first paint — dark by
// default, no flash of the wrong identity. External file (not
// inline) so the Pages CSP can refuse inline scripts.
try {
  document.documentElement.dataset.appearance =
    localStorage.getItem("farolml-appearance") === "branco"
      ? "branco"
      : "preto";
} catch (e) {
  document.documentElement.dataset.appearance = "preto";
}
