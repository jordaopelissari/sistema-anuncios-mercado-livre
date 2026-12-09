// ─────────────────────────────────────────────────────────────────────────────
// Props de formulário dos campos (FIELDS).
//
// Os inputs do app são controlados pelo React e a validação de verdade
// acontece no servidor (a API valida cada DTO). Este módulo só devolve
// objetos vazios e espalháveis (`{...FIELDS.login.username}`), mantendo
// as chamadas idênticas às do código original.
// ─────────────────────────────────────────────────────────────────────────────

type FieldProps = Record<string, never>;

const emptyField: FieldProps = {};

function fieldTree(): unknown {
  return new Proxy(emptyField, {
    get: (target, prop) => {
      if (typeof prop !== "string") return undefined;
      if (prop === "then") return undefined; // nunca parecer uma Promise
      return fieldTree();
    },
    ownKeys: () => [],
    getOwnPropertyDescriptor: () => ({ enumerable: true, configurable: true }),
  });
}

// Sem o tipo das actions (que morreu com o mock), não há como tipar os
// campos: o retorno é `any` — um saco de props vazias, espalháveis.
// Uso: `const FIELDS = actionFields();` — depois `{...FIELDS.x.y}`.
/* eslint-disable @typescript-eslint/no-explicit-any */
export function actionFields(): any {
  return fieldTree();
}
