-- procedures.sql — rotinas armazenadas do Sistema de Anúncios (etapa 32).
--
-- REGRA DE OURO: nenhum SQL de negócio vive no C#. O backend só chama
-- estas rotinas por nome, via Dapper. O SQL mora aqui, versionado junto
-- com o schema (database/schema.sql) e o seed (database/seed.sql).
--
-- Dois tipos de rotina, pelo que o Postgres permite:
--   FUNCTION  → consultas e operações que DEVOLVEM linhas (o Postgres não
--               devolve result set de PROCEDURE sem refcursor, e o Dapper
--               não consome refcursor com naturalidade). Nomeadas sp_*.
--   PROCEDURE → comandos (INSERT/UPDATE/DELETE) que não devolvem linhas.
--               Valores de volta (ex.: o id criado) usam parâmetro INOUT.
-- Chamadas no C#:
--   Dapper: SELECT * FROM sp_anuncios_listar(...)   /   CALL sp_anuncio_criar(...)
--
-- Idempotente: CREATE OR REPLACE em tudo — rodar de novo só atualiza.
-- A API executa este arquivo na subida (bootstrap) e o compose da infra
-- o monta em /docker-entrypoint-initdb.d/02-procedures.sql.

-- ── Ordenação das listas ("Ordenar por") ────────────────────────────────────
-- recentes (padrão): atualizado_em DESC, id DESC.
-- nome_az / nome_za: por título. preco_crescente / preco_decrescente:
-- por preço, com anúncios sem preço sempre por último, nas duas direções.
-- A ordenação é aplicada ANTES do corte offset/limit, nas funções.

-- ── Anúncios: consultas ─────────────────────────────────────────────────────

CREATE OR REPLACE FUNCTION sp_anuncio_obter(p_id integer)
RETURNS SETOF anuncios
LANGUAGE sql STABLE AS $$
    SELECT * FROM anuncios WHERE id = p_id;
$$;

CREATE OR REPLACE FUNCTION sp_anuncios_listar(
    p_loja text, p_stage text, p_search text, p_sort text,
    p_offset integer, p_limit integer)
RETURNS TABLE (
    id integer, loja_id text, titulo text, foto_key text,
    preco numeric, estoque integer, sku text, codigo_barras text,
    part_number text, codigo_oem text, ml_id text, estagio text,
    observacoes text, template_versao integer, template_ativo boolean,
    template_republicado_em timestamptz, preco_mercado numeric,
    ml_sync_status text, ml_sync_mensagem text,
    criado_em timestamptz, atualizado_em timestamptz,
    template_outdated boolean)
LANGUAGE sql STABLE AS $$
    SELECT a.*,
           (a.estagio IN ('publicado', 'pausado')
            AND (COALESCE(a.template_versao, 1) <> c.template_versao
                 OR COALESCE(a.template_ativo, true) <> c.template_ativo))
           AS template_outdated
    FROM anuncios a
    CROSS JOIN configuracoes c
    WHERE c.id = 1
      AND a.loja_id = p_loja
      AND (p_stage IS NULL OR p_stage = '' OR a.estagio = p_stage)
      AND (p_search IS NULL OR p_search = '' OR
           lower(a.titulo) LIKE '%' || lower(p_search) || '%'
           OR (a.sku IS NOT NULL AND lower(a.sku) LIKE '%' || lower(p_search) || '%')
           OR (a.codigo_barras IS NOT NULL AND lower(a.codigo_barras) LIKE '%' || lower(p_search) || '%')
           OR (a.ml_id IS NOT NULL AND lower(a.ml_id) LIKE '%' || lower(p_search) || '%'))
    ORDER BY
        CASE WHEN p_sort = 'nome_az' THEN a.titulo END ASC,
        CASE WHEN p_sort = 'nome_za' THEN a.titulo END DESC,
        CASE WHEN p_sort = 'preco_crescente' THEN a.preco END ASC NULLS LAST,
        CASE WHEN p_sort = 'preco_decrescente' THEN a.preco END DESC NULLS LAST,
        a.atualizado_em DESC, a.id DESC
    OFFSET p_offset
    LIMIT p_limit;
$$;

-- Contagens por etapa da loja + total + quantos casam com etapa/busca.
CREATE OR REPLACE FUNCTION sp_anuncios_contagens(
    p_loja text, p_stage text, p_search text)
RETURNS TABLE (
    fotos bigint, cadastro bigint, revisao bigint, publicado bigint,
    pausado bigint, finalizado bigint, total bigint, filtrado bigint)
LANGUAGE sql STABLE AS $$
    SELECT
        COUNT(*) FILTER (WHERE estagio = 'fotos'),
        COUNT(*) FILTER (WHERE estagio = 'cadastro'),
        COUNT(*) FILTER (WHERE estagio = 'revisao'),
        COUNT(*) FILTER (WHERE estagio = 'publicado'),
        COUNT(*) FILTER (WHERE estagio = 'pausado'),
        COUNT(*) FILTER (WHERE estagio = 'finalizado'),
        COUNT(*),
        COUNT(*) FILTER (WHERE
            (p_stage IS NULL OR p_stage = '' OR estagio = p_stage)
            AND (p_search IS NULL OR p_search = '' OR
                 lower(titulo) LIKE '%' || lower(p_search) || '%'
                 OR (sku IS NOT NULL AND lower(sku) LIKE '%' || lower(p_search) || '%')
                 OR (codigo_barras IS NOT NULL AND lower(codigo_barras) LIKE '%' || lower(p_search) || '%')
                 OR (ml_id IS NOT NULL AND lower(ml_id) LIKE '%' || lower(p_search) || '%')))
    FROM anuncios
    WHERE loja_id = p_loja;
$$;

-- Relatórios: abertos (fotos/cadastro/revisao), publicados, pausados,
-- finalizados e vendas (finalizados — o ganho o front calcula com a taxa).
CREATE OR REPLACE FUNCTION sp_anuncios_relatorio(
    p_loja text, p_report text, p_sort text,
    p_offset integer, p_limit integer)
RETURNS TABLE (
    id integer, loja_id text, titulo text, foto_key text,
    preco numeric, estoque integer, sku text, codigo_barras text,
    part_number text, codigo_oem text, ml_id text, estagio text,
    observacoes text, template_versao integer, template_ativo boolean,
    template_republicado_em timestamptz, preco_mercado numeric,
    ml_sync_status text, ml_sync_mensagem text,
    criado_em timestamptz, atualizado_em timestamptz,
    template_outdated boolean)
LANGUAGE sql STABLE AS $$
    SELECT a.*,
           (a.estagio IN ('publicado', 'pausado')
            AND (COALESCE(a.template_versao, 1) <> c.template_versao
                 OR COALESCE(a.template_ativo, true) <> c.template_ativo))
           AS template_outdated
    FROM anuncios a
    CROSS JOIN configuracoes c
    WHERE c.id = 1
      AND a.loja_id = p_loja
      AND a.estagio = ANY (CASE p_report
            WHEN 'abertos' THEN ARRAY['fotos', 'cadastro', 'revisao']
            WHEN 'publicados' THEN ARRAY['publicado']
            WHEN 'pausados' THEN ARRAY['pausado']
            ELSE ARRAY['finalizado'] END)
    ORDER BY
        CASE WHEN p_sort = 'nome_az' THEN a.titulo END ASC,
        CASE WHEN p_sort = 'nome_za' THEN a.titulo END DESC,
        CASE WHEN p_sort = 'preco_crescente' THEN a.preco END ASC NULLS LAST,
        CASE WHEN p_sort = 'preco_decrescente' THEN a.preco END DESC NULLS LAST,
        a.atualizado_em DESC, a.id DESC
    OFFSET p_offset
    LIMIT p_limit;
$$;

CREATE OR REPLACE FUNCTION sp_anuncios_relatorio_total(
    p_loja text, p_report text)
RETURNS bigint
LANGUAGE sql STABLE AS $$
    SELECT COUNT(*) FROM anuncios
    WHERE loja_id = p_loja
      AND estagio = ANY (CASE p_report
            WHEN 'abertos' THEN ARRAY['fotos', 'cadastro', 'revisao']
            WHEN 'publicados' THEN ARRAY['publicado']
            WHEN 'pausados' THEN ARRAY['pausado']
            ELSE ARRAY['finalizado'] END);
$$;

-- Fila de republicação em massa: publicações vivas (publicado/pausado)
-- cuja identidade de publicação difere da atual.
CREATE OR REPLACE FUNCTION sp_anuncios_fila_republicacao(
    p_loja text, p_sort text, p_offset integer, p_limit integer)
RETURNS TABLE (
    id integer, loja_id text, titulo text, foto_key text,
    preco numeric, estoque integer, sku text, codigo_barras text,
    part_number text, codigo_oem text, ml_id text, estagio text,
    observacoes text, template_versao integer, template_ativo boolean,
    template_republicado_em timestamptz, preco_mercado numeric,
    ml_sync_status text, ml_sync_mensagem text,
    criado_em timestamptz, atualizado_em timestamptz,
    template_outdated boolean)
LANGUAGE sql STABLE AS $$
    SELECT a.*, true AS template_outdated
    FROM anuncios a
    CROSS JOIN configuracoes c
    WHERE c.id = 1
      AND a.loja_id = p_loja
      AND a.estagio IN ('publicado', 'pausado')
      AND (COALESCE(a.template_versao, 1) <> c.template_versao
           OR COALESCE(a.template_ativo, true) <> c.template_ativo)
    ORDER BY
        CASE WHEN p_sort = 'nome_az' THEN a.titulo END ASC,
        CASE WHEN p_sort = 'nome_za' THEN a.titulo END DESC,
        CASE WHEN p_sort = 'preco_crescente' THEN a.preco END ASC NULLS LAST,
        CASE WHEN p_sort = 'preco_decrescente' THEN a.preco END DESC NULLS LAST,
        a.atualizado_em DESC, a.id DESC
    OFFSET p_offset
    LIMIT p_limit;
$$;

CREATE OR REPLACE FUNCTION sp_anuncios_fila_republicacao_total(p_loja text)
RETURNS bigint
LANGUAGE sql STABLE AS $$
    SELECT COUNT(*) FROM anuncios a
    CROSS JOIN configuracoes c
    WHERE c.id = 1
      AND a.loja_id = p_loja
      AND a.estagio IN ('publicado', 'pausado')
      AND (COALESCE(a.template_versao, 1) <> c.template_versao
           OR COALESCE(a.template_ativo, true) <> c.template_ativo);
$$;

CREATE OR REPLACE FUNCTION sp_anuncios_contar_republicacao(p_loja text)
RETURNS bigint
LANGUAGE sql STABLE AS $$
    SELECT sp_anuncios_fila_republicacao_total(p_loja);
$$;

-- Republicação em massa: recarimba os anúncios selecionados com a
-- identidade atual e registra o instante. Anúncio que não está
-- desatualizado — ou não é da loja — é pulado e relatado um a um.
CREATE OR REPLACE FUNCTION sp_anuncios_republicar_lote(
    p_loja text, p_ids integer[], p_versao integer, p_ativo boolean,
    p_agora timestamptz)
RETURNS TABLE (id integer, republicado boolean, mensagem text)
LANGUAGE plpgsql AS $$
DECLARE
    v_id integer;
    v_ad record;
BEGIN
    FOREACH v_id IN ARRAY p_ids LOOP
        SELECT * INTO v_ad FROM anuncios WHERE anuncios.id = v_id AND loja_id = p_loja;
        IF NOT FOUND THEN
            RETURN QUERY SELECT v_id, false, 'Anúncio não encontrado nesta conta.';
            CONTINUE;
        END IF;
        IF v_ad.estagio NOT IN ('publicado', 'pausado')
           OR (COALESCE(v_ad.template_versao, 1) = p_versao
               AND COALESCE(v_ad.template_ativo, true) = p_ativo) THEN
            RETURN QUERY SELECT v_id, false,
                'Este anúncio já está com a identidade atual — nada para republicar.';
            CONTINUE;
        END IF;
        UPDATE anuncios
        SET template_versao = p_versao,
            template_ativo = p_ativo,
            template_republicado_em = p_agora,
            atualizado_em = p_agora
        WHERE anuncios.id = v_id;
        RETURN QUERY SELECT v_id, true,
            'Republicado com a nova identidade (versão ' || p_versao || ') — a descrição foi atualizada na publicação do Mercado Livre (simulação do MVP).';
    END LOOP;
END;
$$;

-- Análise de preços: todos os anúncios da loja que têm preço.
CREATE OR REPLACE FUNCTION sp_precos_analise(p_loja text)
RETURNS TABLE (
    id integer, titulo text, foto_key text, ml_id text, estagio text,
    preco numeric, preco_mercado numeric,
    ml_sync_status text, ml_sync_mensagem text, atualizado_em timestamptz)
LANGUAGE sql STABLE AS $$
    SELECT id, titulo, foto_key, ml_id, estagio, preco, preco_mercado,
           ml_sync_status, ml_sync_mensagem, atualizado_em
    FROM anuncios
    WHERE loja_id = p_loja AND preco IS NOT NULL
    ORDER BY atualizado_em DESC, id DESC;
$$;

-- ── Lojas / banner ───────────────────────────────────────────────────────────

CREATE OR REPLACE FUNCTION sp_lojas_listar()
RETURNS TABLE (
    id text, nome text, tagline text, tema text, logo text,
    logo_personalizado_key text, super_usuario_username text,
    super_usuario_email text, super_usuario_desativado boolean,
    ativa boolean, motivo_inativa text,
    limite_fotos_por_anuncio integer, limite_maximo_fotos integer,
    indice_confianca_ia double precision, atualizado_em timestamptz,
    membros text[])
LANGUAGE sql STABLE AS $$
    SELECT l.*,
           COALESCE((SELECT array_agg(u.username ORDER BY u.username)
                     FROM liberacoes_usuario u WHERE u.loja_id = l.id),
                    ARRAY[]::text[]) AS membros
    FROM lojas l
    ORDER BY l.id;
$$;

CREATE OR REPLACE FUNCTION sp_loja_obter(p_id text)
RETURNS SETOF lojas
LANGUAGE sql STABLE AS $$
    SELECT * FROM lojas WHERE id = p_id;
$$;

-- ── Usuários / liberações / credenciais ─────────────────────────────────────

CREATE OR REPLACE FUNCTION sp_usuarios_listar(p_loja text)
RETURNS SETOF liberacoes_usuario
LANGUAGE sql STABLE AS $$
    SELECT * FROM liberacoes_usuario WHERE loja_id = p_loja ORDER BY username;
$$;

CREATE OR REPLACE FUNCTION sp_credencial_obter(p_username text)
RETURNS SETOF credenciais
LANGUAGE sql STABLE AS $$
    SELECT * FROM credenciais WHERE username = p_username;
$$;

CREATE OR REPLACE FUNCTION sp_solicitacoes_listar()
RETURNS SETOF solicitacoes_credencial
LANGUAGE sql STABLE AS $$
    SELECT * FROM solicitacoes_credencial ORDER BY criado_em DESC;
$$;

-- ── Configurações ────────────────────────────────────────────────────────────

CREATE OR REPLACE FUNCTION sp_configuracao_obter()
RETURNS SETOF configuracoes
LANGUAGE sql STABLE AS $$
    SELECT * FROM configuracoes WHERE id = 1;
$$;

-- ── Catálogo de consulta (lookup por SKU / código de barras) ───────────────

CREATE OR REPLACE FUNCTION sp_catalogo_buscar(p_modo text, p_codigo text)
RETURNS SETOF catalogo_consulta
LANGUAGE sql STABLE AS $$
    SELECT * FROM catalogo_consulta
    WHERE (p_modo = 'sku' AND sku = p_codigo)
       OR (p_modo = 'foto' AND foto_key = p_codigo)
       OR (p_modo <> 'sku' AND p_modo <> 'foto' AND codigo_barras = p_codigo)
    LIMIT 1;
$$;

-- ── Arquivos (o backend serve; o front nunca grava) ─────────────────────────

CREATE OR REPLACE FUNCTION sp_arquivo_obter(p_key text)
RETURNS SETOF arquivos
LANGUAGE sql STABLE AS $$
    SELECT * FROM arquivos WHERE key = p_key;
$$;

-- ── Contagens da plataforma (tela de status / integração) ───────────────────

CREATE OR REPLACE FUNCTION sp_contagens()
RETURNS TABLE (
    lojas bigint, usuarios bigint, credenciais bigint, anuncios bigint,
    solicitacoes bigint, catalogos bigint, arquivos bigint)
LANGUAGE sql STABLE AS $$
    SELECT (SELECT COUNT(*) FROM lojas),
           (SELECT COUNT(*) FROM liberacoes_usuario),
           (SELECT COUNT(*) FROM credenciais),
           (SELECT COUNT(*) FROM anuncios),
           (SELECT COUNT(*) FROM solicitacoes_credencial),
           (SELECT COUNT(*) FROM catalogo_consulta),
           (SELECT COUNT(*) FROM arquivos);
$$;

-- ── Anúncios: comandos ──────────────────────────────────────────────────────

CREATE OR REPLACE PROCEDURE sp_anuncio_criar(
    INOUT p_id integer,
    p_loja text, p_titulo text, p_foto_key text, p_preco numeric,
    p_estoque integer, p_sku text, p_codigo_barras text,
    p_part_number text, p_codigo_oem text, p_ml_id text,
    p_estagio text, p_observacoes text,
    p_criado_em timestamptz, p_atualizado_em timestamptz)
LANGUAGE plpgsql AS $$
BEGIN
    INSERT INTO anuncios (
        loja_id, titulo, foto_key, preco, estoque, sku, codigo_barras,
        part_number, codigo_oem, ml_id, estagio, observacoes,
        criado_em, atualizado_em)
    VALUES (
        p_loja, p_titulo, p_foto_key, p_preco, p_estoque, p_sku,
        p_codigo_barras, p_part_number, p_codigo_oem, p_ml_id,
        p_estagio, p_observacoes, p_criado_em, p_atualizado_em)
    RETURNING id INTO p_id;
END;
$$;

-- Atualização integral da linha: o repositório lê a entidade, o serviço
-- aplica só os campos enviados e o repositório grava a linha inteira.
CREATE OR REPLACE PROCEDURE sp_anuncio_atualizar(
    p_id integer,
    p_loja text, p_titulo text, p_foto_key text, p_preco numeric,
    p_estoque integer, p_sku text, p_codigo_barras text,
    p_part_number text, p_codigo_oem text, p_ml_id text,
    p_estagio text, p_observacoes text,
    p_template_versao integer, p_template_ativo boolean,
    p_template_republicado_em timestamptz, p_preco_mercado numeric,
    p_ml_sync_status text, p_ml_sync_mensagem text,
    p_atualizado_em timestamptz)
LANGUAGE plpgsql AS $$
BEGIN
    UPDATE anuncios SET
        loja_id = p_loja, titulo = p_titulo, foto_key = p_foto_key,
        preco = p_preco, estoque = p_estoque, sku = p_sku,
        codigo_barras = p_codigo_barras, part_number = p_part_number,
        codigo_oem = p_codigo_oem, ml_id = p_ml_id, estagio = p_estagio,
        observacoes = p_observacoes,
        template_versao = p_template_versao,
        template_ativo = p_template_ativo,
        template_republicado_em = p_template_republicado_em,
        preco_mercado = p_preco_mercado,
        ml_sync_status = p_ml_sync_status,
        ml_sync_mensagem = p_ml_sync_mensagem,
        atualizado_em = p_atualizado_em
    WHERE id = p_id;
END;
$$;

CREATE OR REPLACE PROCEDURE sp_anuncio_excluir(p_id integer)
LANGUAGE sql AS $$
    DELETE FROM anuncios WHERE id = p_id;
$$;

-- Preço de mercado atribuído pelo catálogo de preços (análise de preços).
CREATE OR REPLACE PROCEDURE sp_anuncio_definir_preco_mercado(
    p_id integer, p_preco_mercado numeric)
LANGUAGE sql AS $$
    UPDATE anuncios SET preco_mercado = p_preco_mercado WHERE id = p_id;
$$;

-- Correção de preço: novo preço + retorno da (re)publicação no ML.
CREATE OR REPLACE PROCEDURE sp_anuncio_definir_preco(
    p_id integer, p_preco numeric,
    p_ml_sync_status text, p_ml_sync_mensagem text,
    p_atualizado_em timestamptz)
LANGUAGE sql AS $$
    UPDATE anuncios SET
        preco = p_preco,
        ml_sync_status = p_ml_sync_status,
        ml_sync_mensagem = p_ml_sync_mensagem,
        atualizado_em = p_atualizado_em
    WHERE id = p_id;
$$;

-- ── Lojas: comandos ─────────────────────────────────────────────────────────

-- Atualização integral da linha da loja (mesmo padrão do anúncio).
CREATE OR REPLACE PROCEDURE sp_loja_atualizar(
    p_id text, p_nome text, p_tagline text, p_tema text, p_logo text,
    p_logo_key text, p_super_username text, p_super_email text,
    p_super_desativado boolean, p_ativa boolean, p_motivo_inativa text,
    p_limite_fotos integer, p_limite_max integer, p_indice_ia double precision,
    p_atualizado_em timestamptz)
LANGUAGE plpgsql AS $$
BEGIN
    UPDATE lojas SET
        nome = p_nome, tagline = p_tagline, tema = p_tema, logo = p_logo,
        logo_personalizado_key = p_logo_key,
        super_usuario_username = p_super_username,
        super_usuario_email = p_super_email,
        super_usuario_desativado = p_super_desativado,
        ativa = p_ativa, motivo_inativa = p_motivo_inativa,
        limite_fotos_por_anuncio = p_limite_fotos,
        limite_maximo_fotos = p_limite_max,
        indice_confianca_ia = p_indice_ia,
        atualizado_em = p_atualizado_em
    WHERE id = p_id;
END;
$$;

-- Trocar o super usuário apaga os usuários comuns da loja (regra do MVP).
CREATE OR REPLACE PROCEDURE sp_loja_apagar_liberacoes(p_loja text)
LANGUAGE sql AS $$
    DELETE FROM liberacoes_usuario WHERE loja_id = p_loja;
$$;

-- ── Usuários / liberações / credenciais: comandos ───────────────────────────

CREATE OR REPLACE PROCEDURE sp_liberacao_salvar(
    p_loja text, p_username text, p_email text,
    p_criar boolean, p_publicar boolean, p_alterar_preco boolean,
    p_editar_identidade boolean, p_editar_banner boolean,
    p_editar_margem boolean, p_editar_limite_fotos boolean,
    p_editar_indice_ia boolean, p_validar_preco boolean,
    p_ver_relatorios boolean, p_atualizado_em timestamptz)
LANGUAGE plpgsql AS $$
BEGIN
    INSERT INTO liberacoes_usuario (
        loja_id, username, email, criar_anuncios, publicar_anuncios,
        alterar_preco, editar_identidade, editar_banner, editar_margem,
        editar_limite_fotos, editar_indice_ia, validar_preco,
        ver_relatorios, atualizado_em)
    VALUES (
        p_loja, p_username, p_email, p_criar, p_publicar,
        p_alterar_preco, p_editar_identidade, p_editar_banner,
        p_editar_margem, p_editar_limite_fotos, p_editar_indice_ia,
        p_validar_preco, p_ver_relatorios, p_atualizado_em)
    ON CONFLICT (loja_id, username) DO UPDATE SET
        email = EXCLUDED.email,
        criar_anuncios = EXCLUDED.criar_anuncios,
        publicar_anuncios = EXCLUDED.publicar_anuncios,
        alterar_preco = EXCLUDED.alterar_preco,
        editar_identidade = EXCLUDED.editar_identidade,
        editar_banner = EXCLUDED.editar_banner,
        editar_margem = EXCLUDED.editar_margem,
        editar_limite_fotos = EXCLUDED.editar_limite_fotos,
        editar_indice_ia = EXCLUDED.editar_indice_ia,
        validar_preco = EXCLUDED.validar_preco,
        ver_relatorios = EXCLUDED.ver_relatorios,
        atualizado_em = EXCLUDED.atualizado_em;
END;
$$;

-- Cascata: se o SUPER USUÁRIO perdeu uma função, quem ele liberou
-- perde junto (ninguém segura uma liberação que o liberador não tem).
CREATE OR REPLACE PROCEDURE sp_liberacao_cascata_super_usuario(
    p_loja text, p_username text)
LANGUAGE plpgsql AS $$
DECLARE
    v record;
BEGIN
    SELECT * INTO v FROM liberacoes_usuario
    WHERE loja_id = p_loja AND username = p_username;
    IF NOT FOUND THEN RETURN; END IF;
    UPDATE liberacoes_usuario SET
        criar_anuncios = criar_anuncios AND v.criar_anuncios,
        publicar_anuncios = publicar_anuncios AND v.publicar_anuncios,
        alterar_preco = alterar_preco AND v.alterar_preco,
        editar_identidade = editar_identidade AND v.editar_identidade,
        editar_banner = editar_banner AND v.editar_banner,
        editar_margem = editar_margem AND v.editar_margem,
        editar_limite_fotos = editar_limite_fotos AND v.editar_limite_fotos,
        editar_indice_ia = editar_indice_ia AND v.editar_indice_ia,
        validar_preco = validar_preco AND v.validar_preco,
        ver_relatorios = ver_relatorios AND v.ver_relatorios
    WHERE loja_id = p_loja AND username <> p_username;
END;
$$;

-- Cria a credencial ou troca o hash (senha gerada). A senha em texto
-- nunca chega ao banco: só o hash (ver SenhaService no backend).
CREATE OR REPLACE PROCEDURE sp_credencial_salvar(
    p_username text, p_loja_id text, p_papel text, p_senha_hash text,
    p_atualizado_em timestamptz)
LANGUAGE plpgsql AS $$
BEGIN
    INSERT INTO credenciais (username, loja_id, papel, senha_hash, atualizado_em)
    VALUES (p_username, p_loja_id, p_papel, p_senha_hash, p_atualizado_em)
    ON CONFLICT (username) DO UPDATE SET
        loja_id = EXCLUDED.loja_id,
        papel = EXCLUDED.papel,
        senha_hash = EXCLUDED.senha_hash,
        atualizado_em = EXCLUDED.atualizado_em;
END;
$$;

-- Troca de login aprovada: renomeia a credencial e as liberações.
CREATE OR REPLACE PROCEDURE sp_credencial_renomear(
    p_username_antigo text, p_username_novo text)
LANGUAGE plpgsql AS $$
BEGIN
    UPDATE credenciais SET username = p_username_novo
    WHERE username = p_username_antigo;
    UPDATE liberacoes_usuario SET username = p_username_novo
    WHERE username = p_username_antigo;
END;
$$;

-- ── Configurações: comandos ─────────────────────────────────────────────────

CREATE OR REPLACE PROCEDURE sp_configuracao_garantir()
LANGUAGE sql AS $$
    INSERT INTO configuracoes (
        id, campo_inicial_cadastro, aparencia, template_ativo,
        template_html, template_versao, taxa_venda_percent,
        itens_por_pagina, itens_por_pagina_precos,
        itens_por_pagina_relatorios, itens_por_pagina_republicacao,
        atualizado_em)
    VALUES (
        1, 'fotos', 'branco', true, NULL, 1, 17,
        10, 10, 10, 10, now())
    ON CONFLICT (id) DO NOTHING;
$$;

-- Atualização integral da linha única (id = 1). A regra de versão da
-- identidade (subir template_versao quando HTML ou interruptor muda)
-- vive no SERVIÇO — a procedure só grava.
CREATE OR REPLACE PROCEDURE sp_configuracao_atualizar(
    p_campo_inicial text, p_aparencia text,
    p_template_ativo boolean, p_template_html text, p_template_versao integer,
    p_taxa numeric,
    p_itens integer, p_itens_precos integer,
    p_itens_relatorios integer, p_itens_republicacao integer,
    p_atualizado_em timestamptz)
LANGUAGE plpgsql AS $$
BEGIN
    CALL sp_configuracao_garantir();
    UPDATE configuracoes SET
        campo_inicial_cadastro = p_campo_inicial,
        aparencia = p_aparencia,
        template_ativo = p_template_ativo,
        template_html = p_template_html,
        template_versao = p_template_versao,
        taxa_venda_percent = p_taxa,
        itens_por_pagina = p_itens,
        itens_por_pagina_precos = p_itens_precos,
        itens_por_pagina_relatorios = p_itens_relatorios,
        itens_por_pagina_republicacao = p_itens_republicacao,
        atualizado_em = p_atualizado_em
    WHERE id = 1;
END;
$$;

-- ── Solicitações de credencial: comandos ────────────────────────────────────

CREATE OR REPLACE PROCEDURE sp_solicitacao_criar(
    INOUT p_id integer,
    p_loja text, p_username text, p_tipo text, p_novo_username text,
    p_status text, p_criado_em timestamptz)
LANGUAGE plpgsql AS $$
BEGIN
    INSERT INTO solicitacoes_credencial (
        loja_id, username, tipo, novo_username, status, criado_em)
    VALUES (p_loja, p_username, p_tipo, p_novo_username, p_status, p_criado_em)
    RETURNING id INTO p_id;
END;
$$;

CREATE OR REPLACE PROCEDURE sp_solicitacao_resolver(
    p_id integer, p_status text, p_username text)
LANGUAGE sql AS $$
    UPDATE solicitacoes_credencial
    SET status = p_status, username = p_username
    WHERE id = p_id;
$$;

-- ── Arquivos: comando ────────────────────────────────────────────────────────

CREATE OR REPLACE PROCEDURE sp_arquivo_salvar(
    p_key text, p_mime text, p_base64 text, p_atualizado_em timestamptz)
LANGUAGE plpgsql AS $$
BEGIN
    INSERT INTO arquivos (key, mime_type, conteudo_base64, atualizado_em)
    VALUES (p_key, p_mime, p_base64, p_atualizado_em)
    ON CONFLICT (key) DO UPDATE SET
        mime_type = EXCLUDED.mime_type,
        conteudo_base64 = EXCLUDED.conteudo_base64,
        atualizado_em = EXCLUDED.atualizado_em;
END;
$$;
