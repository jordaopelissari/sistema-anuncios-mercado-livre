type FieldProps = Record<string, never>;

const emptyField: FieldProps = {};

function fieldTree(): unknown {
  return new Proxy(emptyField, {
    get: (_target, prop) => {
      if (typeof prop !== "string") return undefined;
      if (prop === "then") return undefined;
      return fieldTree();
    },
    ownKeys: () => [],
    getOwnPropertyDescriptor: () => ({ enumerable: true, configurable: true }),
  });
}

export function actionFields(): any {
  return fieldTree();
}
