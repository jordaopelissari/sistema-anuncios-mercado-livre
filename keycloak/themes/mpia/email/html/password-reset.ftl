<#import "template.ftl" as layout>
<@layout.emailLayout>
  <h1 style="margin:0 0 12px 0;font-size:20px;color:#f1f5f9;">Redefinir sua senha</h1>
  <p style="margin:0 0 20px 0;">Recebemos um pedido para redefinir a senha da sua conta no FarolML. Clique no botão abaixo para criar uma nova senha:</p>
  <p style="margin:0 0 20px 0;">
    <a href="${link}" style="display:inline-block;background-color:#ffcc00;color:#0b1120;font-weight:bold;text-decoration:none;padding:14px 28px;border-radius:10px;">Criar nova senha</a>
  </p>
  <p style="margin:0 0 8px 0;color:#9fb0c7;font-size:13px;">Este link expira em ${linkExpirationFormatter(linkExpiration)} e só pode ser usado uma vez.</p>
  <p style="margin:0;color:#9fb0c7;font-size:13px;">Se o botão não funcionar, copie e cole este endereço no navegador:<br><a href="${link}" style="color:#ffcc00;word-break:break-all;">${link}</a></p>
</@layout.emailLayout>
