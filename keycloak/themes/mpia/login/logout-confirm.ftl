<#-- FarolML logout confirmation — only shown if the direct logout
     (id_token_hint) ever falls back to Keycloak's confirm page.
     Same brand and Portuguese as the login page. -->
<#import "template.ftl" as layout>
<@layout.registrationLayout displayMessage=false; section>
    <#if section = "header">
        <div class="mpia-brand">
            <img class="mpia-brand-logo" src="${url.resourcesPath}/img/logo.svg" alt="FarolML" width="64" height="64" />
            <p class="mpia-brand-title">FarolML</p>
            <p class="mpia-brand-subtitle">Preço certo, buy box sob controle</p>
        </div>
    <#elseif section = "form">
        <div id="kc-form">
          <div id="kc-form-wrapper">
            <p class="mpia-logout-question">Você quer sair do FarolML?</p>
            <form id="kc-logout-confirm" action="${url.logoutConfirmAction}" method="post">
                <div class="${properties.kcFormGroupClass!}">
                    <input type="hidden" name="session_code" value="${logoutConfirm.code}"/>
                    <input tabindex="1" class="${properties.kcButtonClass!} ${properties.kcButtonPrimaryClass!} ${properties.kcButtonBlockClass!} ${properties.kcButtonLargeClass!}" name="confirmLogout" id="kc-logout" type="submit" value="Sair"/>
                </div>
            </form>
          </div>
        </div>
    </#if>
</@layout.registrationLayout>
