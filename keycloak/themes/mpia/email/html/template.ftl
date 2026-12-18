<#macro emailLayout>
<!DOCTYPE html>
<html lang="pt-BR">
<body style="margin:0;padding:0;background-color:#0b1120;font-family:Arial,Helvetica,sans-serif;">
  <table role="presentation" width="100%" cellpadding="0" cellspacing="0" style="background-color:#0b1120;padding:32px 16px;">
    <tr><td align="center">
      <table role="presentation" width="520" cellpadding="0" cellspacing="0" style="max-width:520px;width:100%;background-color:#111a2e;border:1px solid #22304d;border-radius:14px;">
        <tr><td style="padding:32px 36px 8px 36px;">
          <table role="presentation" cellpadding="0" cellspacing="0"><tr>
            <td style="background-color:#ffcc00;border-radius:10px;padding:10px 14px;font-size:18px;font-weight:bold;color:#0b1120;letter-spacing:1px;">FAROLML</td>
            <td style="padding-left:14px;color:#9fb0c7;font-size:13px;">Preço certo, buy box sob controle</td>
          </tr></table>
        </td></tr>
        <tr><td style="padding:16px 36px 32px 36px;color:#f1f5f9;font-size:15px;line-height:1.6;">
          <#nested>
        </td></tr>
        <tr><td style="padding:0 36px 28px 36px;color:#9fb0c7;font-size:12px;line-height:1.5;border-top:1px solid #22304d;">
          <p style="margin:16px 0 0 0;">FarolML — inteligência de preço para quem vende no Mercado Livre.</p>
          <p style="margin:4px 0 0 0;">Se você não pediu este e-mail, ignore esta mensagem.</p>
        </td></tr>
      </table>
    </td></tr>
  </table>
</body>
</html>
</#macro>
