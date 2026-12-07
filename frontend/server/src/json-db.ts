// ─────────────────────────────────────────────────────────────────────────────
// json-db.ts — o "banco" do servidor mock: direto no JSON, sem SQLite.
//
// Resposta curta à pergunta do dono: NÃO precisa de SQLite. Este módulo
// guarda as tabelas do mock em memória (arrays de objetos comuns) e o
// arquivo `data/mock.json` é a única persistência: toda escrita
// (insert/update/delete) termina com o documento JSON regravado no
// disco pelo servidor (ver persistMockDocument em mock-json.ts e o
// `onSaveDocument` em index.ts).
//
// A API imita de propósito o pedacinho do Drizzle que as actions usam
// — select/from/where/orderBy/limit, insert/values/returning,
// update/set/where, delete/where, e os ajudantes eq/and/desc — para o
// resto do código continuar igual e fácil de ler. Não é um ORM: é uma
// lojinha de arrays com a mesma "forma de falar".
//
// Quem for manter: para entender um handler, ignore este arquivo e
// leia a chamada como SQL mental — `db.select().from(ads).where(eq(
// ads.storeId, "uniao"))` é "traga os anúncios da loja uniao".
// ─────────────────────────────────────────────────────────────────────────────

/** Uma coluna de uma tabela: só precisa saber a que tabela e campo é.
 *  O genérico T é o tipo do valor do campo (só para o TypeScript). */
export type Column<T = any> = {
  readonly table: string;
  readonly key: string;
  readonly __value?: T;
};

/** Condição de filtro: igualdade, ou várias igualdades juntas (AND). */
export type Condition =
  | { readonly kind: "eq"; readonly column: Column; readonly value: unknown }
  | { readonly kind: "and"; readonly parts: readonly Condition[] };

export function eq<T>(column: Column<T>, value: T | unknown): Condition {
  return { kind: "eq", column, value };
}

export function and(...parts: Condition[]): Condition {
  return { kind: "and", parts };
}

/** Ordenação decrescente de uma coluna (a crescente é a coluna pura). */
export type Order = { readonly column: Column<any>; readonly descending: boolean };

export function desc(column: Column<any>): Order {
  return { column, descending: true };
}

export function asc(column: Column<any>): Order {
  return { column, descending: false };
}

function isOrder(value: Column<any> | Order): value is Order {
  return "descending" in value;
}

function matches(row: Record<string, unknown>, cond?: Condition): boolean {
  if (!cond) return true;
  if (cond.kind === "and") return cond.parts.every((p) => matches(row, p));
  return row[cond.column.key] === cond.value;
}

function compareValues(a: unknown, b: unknown): number {
  if (a === b) return 0;
  if (a === null || a === undefined) return -1;
  if (b === null || b === undefined) return 1;
  if (a instanceof Date && b instanceof Date) return a.getTime() - b.getTime();
  if (typeof a === "number" && typeof b === "number") return a - b;
  return String(a) < String(b) ? -1 : 1;
}

/**
 * Uma tabela do mock. Em tempo de execução é um objeto simples com
 * uma Column por campo; os genéricos Row/Insert existem só para o
 * TypeScript (`typeof tabela.$inferSelect` continua funcionando como
 * no Drizzle, para os tipos das actions não mudarem).
 */
export type Table<Row, Insert> = {
  $inferSelect: Row;
  $inferInsert: Insert;
  /** Nome interno da tabela (a chave do mapa de linhas). */
  readonly __table: string;
  /** Valores assumidos num insert quando o campo não vem. */
  readonly __defaults: Record<string, unknown>;
  /** Quando true, um insert sem `id` recebe max(id)+1 (anúncios etc). */
  readonly __autoId: boolean;
} & { readonly [K in keyof Row]: Column<Row[K]> };

export function createTable<Row, Insert>(
  name: string,
  keys: readonly string[],
  options?: {
    defaults?: Record<string, unknown>;
    autoId?: boolean;
  },
): Table<Row, Insert> {
  const table: Record<string, unknown> = {
    __table: name,
    __defaults: options?.defaults ?? {},
    __autoId: options?.autoId ?? false,
  };
  for (const key of keys) {
    table[key] = { table: name, key } satisfies Column;
  }
  return table as Table<Row, Insert>;
}

/** As seções do JSON que não são tabelas: viajam junto no mesmo arquivo. */
export type JsonExtras = {
  logos: Record<string, { mime: string; base64: string }>;
  // As fotos de exemplo e os logos padrao das lojas, tambem em base64
  // dentro do documento (imagens.fotos_exemplo / imagens.logos_padrao):
  // sao o "banco" de fotos do mock, o mesmo conteudo que a API C#
  // guarda na tabela arquivos (fotos/<key> e logos-padrao/<key>).
  fotosExemplo: Record<string, { mime: string; base64: string }>;
  logosPadrao: Record<string, { mime: string; base64: string }>;
  catalogos: unknown;
  padroes: Record<string, unknown> | null;
};

/** Só o que os builders usam em tempo de execução de uma tabela. */
type AnyTable = {
  readonly __table: string;
  readonly __defaults: Record<string, unknown>;
  readonly __autoId: boolean;
};
type RowRecord = Record<string, unknown>;

/** O resultado de um select parcial: { apelido: coluna } -> { apelido: valor }. */
export type SelectionResult<Sel> = {
  [K in keyof Sel]: Sel[K] extends Column<infer T> ? T : never;
};

/**
 * O banco em memória. As linhas vivem em arrays por tabela; o texto
 * JSON em `data/mock.json` é montado a partir delas por mock-json.ts
 * a cada escrita. `onSaveDocument` é ligado pelo servidor HTTP: é ele
 * quem grava o texto no arquivo.
 */
export class JsonDatabase {
  private tables = new Map<string, RowRecord[]>();

  /** Catálogos, padrões e logos em base64 — seções só-do-JSON. */
  readonly extras: JsonExtras = { logos: {}, fotosExemplo: {}, logosPadrao: {}, catalogos: null, padroes: null };

  /** Último texto do documento JSON montado (o conteúdo do arquivo). */
  documentText: string | null = null;

  /** Chamado com o texto do documento a cada salvamento. */
  onSaveDocument: ((text: string) => void) | null = null;

  saveDocumentText(text: string): void {
    this.documentText = text;
    this.onSaveDocument?.(text);
  }

  /** As linhas vivas de uma tabela (uso interno dos builders). */
  rows(table: AnyTable | string): RowRecord[] {
    const name = typeof table === "string" ? table : table.__table;
    let rows = this.tables.get(name);
    if (!rows) {
      rows = [];
      this.tables.set(name, rows);
    }
    return rows;
  }

  /** True quando nenhuma tabela tem linha (primeira execução). */
  isEmpty(): boolean {
    for (const rows of this.tables.values()) {
      if (rows.length > 0) return false;
    }
    return true;
  }

  select(): SelectBuilder<any>;
  select<Sel extends Record<string, Column<any>>>(
    selection: Sel,
  ): SelectBuilder<SelectionResult<Sel>>;
  select(selection?: Record<string, Column<any>>): SelectBuilder<any> {
    return new SelectBuilder(this, selection);
  }

  insert<Row, Ins>(table: Table<Row, Ins>): InsertBuilder<Ins> {
    return new InsertBuilder(this, table as AnyTable);
  }

  update<Row>(table: Table<Row, unknown>): UpdateBuilder<Row> {
    return new UpdateBuilder(this, table as AnyTable);
  }

  delete(table: AnyTable): DeleteBuilder {
    return new DeleteBuilder(this, table);
  }
}

/** Um builder que se comporta como Promise quando chega o `await`. */
abstract class Thenable<T> implements PromiseLike<T> {
  private promise: Promise<T> | null = null;

  protected abstract run(): T;

  private exec(): Promise<T> {
    if (!this.promise) {
      this.promise = Promise.resolve().then(() => this.run());
    }
    return this.promise;
  }

  then<TResult1 = T, TResult2 = never>(
    onfulfilled?: ((value: T) => TResult1 | PromiseLike<TResult1>) | null,
    onrejected?: ((reason: unknown) => TResult2 | PromiseLike<TResult2>) | null,
  ): Promise<TResult1 | TResult2> {
    return this.exec().then(onfulfilled, onrejected);
  }
}

class SelectBuilder<Row> extends Thenable<Row[]> {
  private table: AnyTable | null = null;
  private condition: Condition | undefined;
  private orders: Order[] = [];
  private limitCount: number | undefined;

  constructor(
    private db: JsonDatabase,
    private selection?: Record<string, Column<any>>,
  ) {
    super();
  }

  from(table: AnyTable): this {
    this.table = table;
    return this;
  }

  where(condition: Condition): this {
    this.condition = condition;
    return this;
  }

  orderBy(...orders: Array<Column<any> | Order>): this {
    this.orders = orders.map((o) =>
      isOrder(o) ? o : { column: o, descending: false },
    );
    return this;
  }

  limit(count: number): this {
    this.limitCount = count;
    return this;
  }

  protected run(): Row[] {
    if (!this.table) throw new Error("select sem from().");
    let rows = this.db
      .rows(this.table)
      .filter((row) => matches(row, this.condition));
    if (this.orders.length > 0) {
      const orders = this.orders;
      rows = [...rows].sort((a, b) => {
        for (const order of orders) {
          const cmp = compareValues(
            a[order.column.key],
            b[order.column.key],
          );
          if (cmp !== 0) return order.descending ? -cmp : cmp;
        }
        return 0;
      });
    }
    if (this.limitCount !== undefined) rows = rows.slice(0, this.limitCount);
    if (!this.selection) return rows.map((row) => ({ ...row })) as Row[];
    const selection = this.selection;
    return rows.map((row) => {
      const out: RowRecord = {};
      for (const [alias, column] of Object.entries(selection)) {
        out[alias] = row[column.key];
      }
      return out;
    }) as Row[];
  }
}

class InsertBuilder<Ins> extends Thenable<RowRecord[]> {
  private input: RowRecord[] = [];

  constructor(
    private db: JsonDatabase,
    private table: AnyTable,
  ) {
    super();
  }

  values(values: Ins | Ins[]): this {
    this.input = (Array.isArray(values) ? values : [values]) as RowRecord[];
    return this;
  }

  /** Como no Drizzle: devolve os campos pedidos das linhas inseridas. */
  returning<Sel extends Record<string, Column<any>>>(
    selection: Sel,
  ): PromiseLike<Array<SelectionResult<Sel>>> {
    return Promise.resolve()
      .then(() => this.run())
      .then((inserted) =>
        inserted.map((row) => {
          const out: RowRecord = {};
          for (const [alias, column] of Object.entries(selection)) {
            out[alias] = row[column.key];
          }
          return out;
        }),
      ) as PromiseLike<Array<SelectionResult<Sel>>>;
  }

  protected run(): RowRecord[] {
    const rows = this.db.rows(this.table);
    const inserted: RowRecord[] = [];
    for (const values of this.input) {
      const row: RowRecord = {};
      for (const [key, fallback] of Object.entries(this.table.__defaults)) {
        row[key] =
          typeof fallback === "function"
            ? (fallback as () => unknown)()
            : fallback;
      }
      for (const [key, value] of Object.entries(values)) {
        if (value !== undefined) row[key] = value;
      }
      if (this.table.__autoId && typeof row["id"] !== "number") {
        row["id"] =
          rows.reduce(
            (max, r) => Math.max(max, typeof r["id"] === "number" ? r["id"] : 0),
            0,
          ) + 1;
      }
      rows.push(row);
      inserted.push({ ...row });
    }
    return inserted;
  }
}

class UpdateBuilder<Row> extends Thenable<void> {
  private patch: RowRecord = {};
  private condition: Condition | undefined;

  constructor(
    private db: JsonDatabase,
    private table: AnyTable,
  ) {
    super();
  }

  set(patch: Partial<Row> | RowRecord): this {
    this.patch = patch;
    return this;
  }

  where(condition: Condition): this {
    this.condition = condition;
    return this;
  }

  protected run(): void {
    for (const row of this.db.rows(this.table)) {
      if (!matches(row, this.condition)) continue;
      for (const [key, value] of Object.entries(this.patch)) {
        if (value !== undefined) row[key] = value;
      }
    }
  }
}

class DeleteBuilder extends Thenable<void> {
  private condition: Condition | undefined;

  constructor(
    private db: JsonDatabase,
    private table: AnyTable,
  ) {
    super();
  }

  where(condition: Condition): this {
    this.condition = condition;
    return this;
  }

  protected run(): void {
    const rows = this.db.rows(this.table);
    const kept = rows.filter((row) => !matches(row, this.condition));
    rows.length = 0;
    rows.push(...kept);
  }
}
