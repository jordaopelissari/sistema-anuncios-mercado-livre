<#-- MPIA reset-password page (Keycloak 26, parent "keycloak").
     Same brand as the login page and the public home: fixed light-gray
     palette, no black. Labels hardcoded in Portuguese (see login.ftl). -->
<#import "template.ftl" as layout>
<@layout.registrationLayout displayMessage=!messagesPerField.existsError('username') displayInfo=true; section>
    <#if section = "header">
        <div class="mpia-brand">
            <img class="mpia-brand-logo" src="${url.resourcesPath}/img/logo.svg" alt="Painel de Anúncios" width="48" height="48" />
            <p class="mpia-brand-title">Painel de Anúncios</p>
            <p class="mpia-brand-subtitle">Gestão de anúncios · Mercado Livre</p>
        </div>
    <#elseif section = "form">
        <form id="kc-reset-password-form" action="${url.loginAction}" method="post">
            <div class="${properties.kcFormGroupClass!}">
                <label for="username" class="${properties.kcLabelClass!}">Usuário ou e-mail</label>
                <input type="text" id="username" name="username" class="${properties.kcInputClass!}" autofocus value="${(auth.attemptedUsername!'')}" aria-invalid="<#if messagesPerField.existsError('username')>true</#if>"/>
                <#if messagesPerField.existsError('username')>
                    <span id="input-error-username" class="${properties.kcInputErrorMessageClass!}" aria-live="polite">
                        ${kcSanitize(messagesPerField.get('username'))?no_esc}
                    </span>
                </#if>
            </div>
            <div class="${properties.kcFormGroupClass!}">
                <div id="kc-form-buttons" class="${properties.kcFormGroupClass!}">
                    <input class="${properties.kcButtonClass!} ${properties.kcButtonPrimaryClass!} ${properties.kcButtonBlockClass!} ${properties.kcButtonLargeClass!}" type="submit" value="Enviar e-mail de recuperação"/>
                </div>
            </div>
        </form>
    <#elseif section = "info" >
        <div id="kc-info-message">
            <p>Vamos enviar um e-mail com o link para criar uma senha nova.</p>
            <p><a href="${url.loginUrl}">Voltar ao acesso</a></p>
        </div>
    </#if>
</@layout.registrationLayout>
