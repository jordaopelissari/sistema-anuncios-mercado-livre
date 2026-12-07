// ─────────────────────────────────────────────────────────────────────────────
// Substituto local do `@hatch/space-sdk/fields`.
//
// No ambiente original, `actionFields` é uma macro que gera, para cada
// campo de cada action, as props de formulário daquele campo (nome e
// metadados de validação). Fora da plataforma esses metadados não têm
// para onde ir — os inputs do app são controlados pelo React e a
// validação de verdade acontece no servidor (schemas Zod das actions).
// Este substituto devolve objetos vazios e espalháveis (`{...FIELDS.x.y}`),
// mantendo as chamadas idênticas às do código original.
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

/** Uso: `const FIELDS = actionFields<typeof Actions>();` */
export function actionFields<TActions>(): {
  [Action in keyof TActions]: Record<string, FieldProps>;
} {
  return fieldTree() as never;
}
