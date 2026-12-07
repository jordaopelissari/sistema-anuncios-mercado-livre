// The ads' visual identity: ONE single HTML model with a
// {{descricao}} placeholder, its built-in default, and the backend's
// validation of which published ads still carry an older identity.
//
// The {{descricao}} placeholder is the per-item part (each ad's own
// text goes there); everything else — cabeçalho, frete, envio,
// garantia, pagamento, devoluções — is general and written directly
// inside the HTML. There are no separate block fields: editing this
// one HTML is what shows up in the ads. These are the built-in
// defaults served when nothing was saved yet; the HTML is editable on
// the Configurações page.

import type { Ctx } from "./space-sdk";
import { eq } from "./json-db";
import * as schema from "./schema";

export const DEFAULT_AD_TEMPLATE = {
  enabled: true,
  html: [
    '<div style="font-family: Arial, Helvetica, sans-serif; color: #1a1a1e; max-width: 760px; margin: 0 auto;">',
    '  <div style="background: #1a1a1e; color: #ffe600; padding: 14px 18px; border-radius: 8px 8px 0 0;">',
    '    <p style="margin: 0; font-size: 20px; font-weight: bold; letter-spacing: 0.5px;">UNIÃO AUTO PEÇAS</p>',
    '    <p style="margin: 2px 0 0; font-size: 12px; color: #f5f4f0;">Peças com procedência · Vendedor Allef</p>',
    "  </div>",
    '  <div style="border: 1px solid #e4e1d8; border-top: none; padding: 16px 18px; font-size: 14px; line-height: 1.55;">',
    "    {{descricao}}",
    "  </div>",
    '  <div style="border: 1px solid #e4e1d8; border-top: none; padding: 16px 18px; font-size: 13px; line-height: 1.55;">',
    '    <p style="margin: 0 0 8px; font-size: 14px; font-weight: bold;">FRETE E PRAZOS</p>',
    '    <table style="width: 100%; border-collapse: collapse; font-size: 13px;">',
    '      <tr><th style="text-align: left; border: 1px solid #e4e1d8; background: #f5f4f0; padding: 6px 8px;">Região</th><th style="text-align: left; border: 1px solid #e4e1d8; background: #f5f4f0; padding: 6px 8px;">Prazo estimado</th><th style="text-align: left; border: 1px solid #e4e1d8; background: #f5f4f0; padding: 6px 8px;">Frete</th></tr>',
    '      <tr><td style="border: 1px solid #e4e1d8; padding: 6px 8px;">Capital e região metropolitana</td><td style="border: 1px solid #e4e1d8; padding: 6px 8px;">1 a 2 dias úteis</td><td style="border: 1px solid #e4e1d8; padding: 6px 8px;">Calculado pelo Mercado Envios</td></tr>',
    '      <tr><td style="border: 1px solid #e4e1d8; padding: 6px 8px;">Interior do estado</td><td style="border: 1px solid #e4e1d8; padding: 6px 8px;">2 a 4 dias úteis</td><td style="border: 1px solid #e4e1d8; padding: 6px 8px;">Calculado pelo Mercado Envios</td></tr>',
    '      <tr><td style="border: 1px solid #e4e1d8; padding: 6px 8px;">Demais regiões do Brasil</td><td style="border: 1px solid #e4e1d8; padding: 6px 8px;">3 a 10 dias úteis</td><td style="border: 1px solid #e4e1d8; padding: 6px 8px;">Calculado pelo Mercado Envios</td></tr>',
    "    </table>",
    '    <p style="margin: 12px 0 0;"><strong>Envio:</strong> postamos em até 1 dia útil após a confirmação do pagamento, em embalagem reforçada e com o código de rastreio no anúncio. Retirada na loja disponível sem custo — combine pelo chat.</p>',
    '    <p style="margin: 8px 0 0;"><strong>Garantia:</strong> garantia de 90 dias contra defeitos. Guarde a embalagem e a etiqueta da peça para qualquer troca.</p>',
    '    <p style="margin: 8px 0 0;"><strong>Pagamento:</strong> pelo Mercado Pago — cartão de crédito, Pix ou boleto, com a compra protegida pelo Mercado Livre.</p>',
    '    <p style="margin: 8px 0 0;"><strong>Devoluções:</strong> você tem 7 dias corridos após o recebimento para devolver a peça sem uso, na embalagem original e com a etiqueta. A peça passa por conferência e o reembolso segue as regras do Mercado Livre.</p>',
    '    <p style="margin: 8px 0 0;"><strong>Peças usadas:</strong> peças usadas podem conter marcas de uso e detalhes de desgaste — sempre mostrados nas fotos e descritos no anúncio. O que você vê é o que você recebe.</p>',
    "  </div>",
    '  <div style="background: #f5f4f0; border: 1px solid #e4e1d8; border-top: none; border-radius: 0 0 8px 8px; padding: 12px 18px; font-size: 12px; color: #6f6a5e;">',
    "    <p style=\"margin: 0;\">Em caso de dúvida sobre a aplicação, chame no chat antes de comprar — respondemos rápido e conferimos a peça com você.</p>",
    "  </div>",
    "</div>",
  ].join("\n"),
};

export type AdRow = typeof schema.ads.$inferSelect;

// The identity state an ad is compared against: the model's version
// AND whether the HTML filling is enabled.
export type TemplateState = { version: number; enabled: boolean };

// The current state of the visual-identity model (app_settings): its
// version AND whether the HTML filling is enabled. The version is
// bumped by updateSettings on every identity save — the backend
// validates whether a save changed the identity and answers in the
// template_changed flag (MVP mock: an identity save always reports a
// change). Ads stamp BOTH values when they are published, so the
// backend can tell which published ads still carry an older, different
// identity state in their Mercado Livre description — a different
// HTML version, or the switch flipped since publication.
export async function currentTemplateState(ctx: Ctx): Promise<TemplateState> {
  const db = ctx.db<typeof schema>();
  const rows = await db
    .select({
      v: schema.appSettings.adTemplateVersion,
      e: schema.appSettings.adTemplateEnabled,
    })
    .from(schema.appSettings)
    .where(eq(schema.appSettings.id, 1))
    .limit(1);
  return {
    version: rows[0]?.v ?? 1,
    enabled: rows[0]?.e ?? DEFAULT_AD_TEMPLATE.enabled,
  };
}

// Backend validation of one ad against the current identity state: a
// live publication (publicado/pausado) is outdated when the identity it
// went out with — version or switch state — differs from the current
// one. Legacy stamps read as version 1 with the HTML enabled (the
// identity's default state when those ads were published).
export function templateOutdated(row: AdRow, current: TemplateState): boolean {
  if (row.stage !== "publicado" && row.stage !== "pausado") return false;
  return (
    (row.templateVersion ?? 1) !== current.version ||
    (row.templateEnabled ?? true) !== current.enabled
  );
}
