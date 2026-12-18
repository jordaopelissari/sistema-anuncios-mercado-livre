-- procedures.sql — stored routines for the Ads System (step 32;
-- identifiers renamed to English in step 34 / upgrade).
--
-- GOLDEN RULE: no business SQL lives in C#. The backend only calls
-- these routines by name, via Dapper. The SQL lives here, versioned
-- together with the schema (database/schema.sql) and the seed
-- (database/seed.sql).
--
-- Two routine kinds, per what Postgres allows:
--   FUNCTION  → queries and operations that RETURN rows (Postgres does not
--               return a result set from a PROCEDURE without a refcursor,
--               and Dapper does not consume refcursors naturally). Named sp_*.
--   PROCEDURE → commands (INSERT/UPDATE/DELETE) that return no rows.
--               Return values (e.g. the created id) use an INOUT parameter.
-- Calls in C#:
--   Dapper: SELECT * FROM sp_ads_list(...)   /   CALL sp_ad_create(...)
--
-- Idempotent: every sp_* routine is dropped first (block below) and
-- then recreated, so re-running always lands on the current shape.
-- The API runs this file on startup (bootstrap) and the infra compose
-- mounts it at /docker-entrypoint-initdb.d/02-procedures.sql.
--
-- Why drop first: when a table gains columns, the return type of
-- RETURNS SETOF <table> / RETURNS TABLE functions changes and
-- CREATE OR REPLACE fails with 42P13 ("cannot change return type of
-- existing function") on any volume created before the new columns —
-- which killed the API bootstrap (sp_companies_list, 2026-12-17).
-- Dropping every sp_* routine regardless of signature also removes
-- old overloads from volumes of any age. Nothing outside this file
-- depends on these routines (no views/triggers; C# calls by name),
-- and they are all recreated immediately below in the same run.

DO $$
DECLARE
    routine record;
BEGIN
    FOR routine IN
        SELECT p.oid::regprocedure AS signature
        FROM pg_proc p
        JOIN pg_namespace n ON n.oid = p.pronamespace
        WHERE n.nspname = 'public'
          AND p.proname LIKE 'sp\_%'
    LOOP
        EXECUTE 'DROP ROUTINE IF EXISTS ' || routine.signature || ' CASCADE';
    END LOOP;
END
$$;
--
-- Text columns that can be NULL are returned with COALESCE(..., '')
-- so the app never receives null (the app has no nullable strings).

-- ── List ordering ("Sort by") ───────────────────────────────────────────────
-- recent (default): updated_at DESC, id DESC.
-- nome_az / nome_za: by title. preco_crescente / preco_decrescente:
-- by price, with ads without a price always last, in both directions.
-- Ordering is applied BEFORE the offset/limit cut, in the functions.
-- (nome_az, nome_za, preco_crescente, preco_decrescente are sort-key
-- values sent by the front — the API contract, not identifiers.)

-- ── Ads: queries ─────────────────────────────────────────────────────

DROP FUNCTION IF EXISTS sp_ad_get(integer);
CREATE OR REPLACE FUNCTION sp_ad_get(p_id integer)
RETURNS SETOF ads
LANGUAGE sql STABLE AS $$
    SELECT id, company_id, title, COALESCE(photo_key, ''), price, stock,
           COALESCE(sku, ''), COALESCE(barcode, ''), COALESCE(part_number, ''),
           COALESCE(oem_code, ''), COALESCE(ml_id, ''), stage, COALESCE(notes, ''),
           template_version, template_active, template_republished_at,
           market_price, COALESCE(ml_sync_status, ''), COALESCE(ml_sync_message, ''),
           created_at, updated_at,
           condition, catalog_product_id, catalog_listing,
           visits, sales_count, published_at
    FROM ads WHERE id = p_id;
$$;

CREATE OR REPLACE FUNCTION sp_ads_list(
    p_company text, p_stage text, p_search text, p_sort text,
    p_offset integer, p_limit integer)
RETURNS TABLE (
    id integer, company_id text, title text, photo_key text,
    price numeric, stock integer, sku text, barcode text,
    part_number text, oem_code text, ml_id text, stage text,
    notes text, template_version integer, template_active boolean,
    template_republished_at timestamptz, market_price numeric,
    ml_sync_status text, ml_sync_message text,
    created_at timestamptz, updated_at timestamptz,
    template_outdated boolean)
LANGUAGE sql STABLE AS $$
    SELECT a.id, a.company_id, a.title, COALESCE(a.photo_key, ''), a.price,
           a.stock, COALESCE(a.sku, ''), COALESCE(a.barcode, ''),
           COALESCE(a.part_number, ''), COALESCE(a.oem_code, ''),
           COALESCE(a.ml_id, ''), a.stage, COALESCE(a.notes, ''),
           a.template_version, a.template_active, a.template_republished_at,
           a.market_price, COALESCE(a.ml_sync_status, ''),
           COALESCE(a.ml_sync_message, ''), a.created_at, a.updated_at,
           (a.stage IN ('publicado', 'pausado')
            AND (COALESCE(a.template_version, 1) <> c.template_version
                 OR COALESCE(a.template_active, true) <> c.template_active))
           AS template_outdated
    FROM ads a
    CROSS JOIN settings c
    WHERE c.id = 1
      AND a.company_id = p_company
      AND (p_stage IS NULL OR p_stage = '' OR a.stage = p_stage)
      AND (p_search IS NULL OR p_search = '' OR
           lower(a.title) LIKE '%' || lower(p_search) || '%'
           OR (a.sku IS NOT NULL AND lower(a.sku) LIKE '%' || lower(p_search) || '%')
           OR (a.barcode IS NOT NULL AND lower(a.barcode) LIKE '%' || lower(p_search) || '%')
           OR (a.ml_id IS NOT NULL AND lower(a.ml_id) LIKE '%' || lower(p_search) || '%'))
    ORDER BY
        CASE WHEN p_sort = 'nome_az' THEN a.title END ASC,
        CASE WHEN p_sort = 'nome_za' THEN a.title END DESC,
        CASE WHEN p_sort = 'preco_crescente' THEN a.price END ASC NULLS LAST,
        CASE WHEN p_sort = 'preco_decrescente' THEN a.price END DESC NULLS LAST,
        a.updated_at DESC, a.id DESC
    OFFSET p_offset
    LIMIT p_limit;
$$;

-- Counts per stage for the company + total + how many match stage/search.
CREATE OR REPLACE FUNCTION sp_ads_counts(
    p_company text, p_stage text, p_search text)
RETURNS TABLE (
    photos bigint, registration bigint, review bigint, published bigint,
    paused bigint, finished bigint, total bigint, filtered bigint)
LANGUAGE sql STABLE AS $$
    SELECT
        COUNT(*) FILTER (WHERE stage = 'fotos'),
        COUNT(*) FILTER (WHERE stage = 'cadastro'),
        COUNT(*) FILTER (WHERE stage = 'revisao'),
        COUNT(*) FILTER (WHERE stage = 'publicado'),
        COUNT(*) FILTER (WHERE stage = 'pausado'),
        COUNT(*) FILTER (WHERE stage = 'finalizado'),
        COUNT(*),
        COUNT(*) FILTER (WHERE
            (p_stage IS NULL OR p_stage = '' OR stage = p_stage)
            AND (p_search IS NULL OR p_search = '' OR
                 lower(title) LIKE '%' || lower(p_search) || '%'
                 OR (sku IS NOT NULL AND lower(sku) LIKE '%' || lower(p_search) || '%')
                 OR (barcode IS NOT NULL AND lower(barcode) LIKE '%' || lower(p_search) || '%')
                 OR (ml_id IS NOT NULL AND lower(ml_id) LIKE '%' || lower(p_search) || '%')))
    FROM ads
    WHERE company_id = p_company;
$$;

-- Reports: open (fotos/cadastro/revisao), published, paused,
-- finished, and sales (finished — the front computes the gain with the fee).
-- (fotos, cadastro, revisao are stage values stored in the data.)
CREATE OR REPLACE FUNCTION sp_ads_report(
    p_company text, p_report text, p_sort text,
    p_offset integer, p_limit integer)
RETURNS TABLE (
    id integer, company_id text, title text, photo_key text,
    price numeric, stock integer, sku text, barcode text,
    part_number text, oem_code text, ml_id text, stage text,
    notes text, template_version integer, template_active boolean,
    template_republished_at timestamptz, market_price numeric,
    ml_sync_status text, ml_sync_message text,
    created_at timestamptz, updated_at timestamptz,
    template_outdated boolean)
LANGUAGE sql STABLE AS $$
    SELECT a.id, a.company_id, a.title, COALESCE(a.photo_key, ''), a.price,
           a.stock, COALESCE(a.sku, ''), COALESCE(a.barcode, ''),
           COALESCE(a.part_number, ''), COALESCE(a.oem_code, ''),
           COALESCE(a.ml_id, ''), a.stage, COALESCE(a.notes, ''),
           a.template_version, a.template_active, a.template_republished_at,
           a.market_price, COALESCE(a.ml_sync_status, ''),
           COALESCE(a.ml_sync_message, ''), a.created_at, a.updated_at,
           (a.stage IN ('publicado', 'pausado')
            AND (COALESCE(a.template_version, 1) <> c.template_version
                 OR COALESCE(a.template_active, true) <> c.template_active))
           AS template_outdated
    FROM ads a
    CROSS JOIN settings c
    WHERE c.id = 1
      AND a.company_id = p_company
      AND a.stage = ANY (CASE p_report
            WHEN 'abertos' THEN ARRAY['fotos', 'cadastro', 'revisao']
            WHEN 'publicados' THEN ARRAY['publicado']
            WHEN 'pausados' THEN ARRAY['pausado']
            ELSE ARRAY['finalizado'] END)
    ORDER BY
        CASE WHEN p_sort = 'nome_az' THEN a.title END ASC,
        CASE WHEN p_sort = 'nome_za' THEN a.title END DESC,
        CASE WHEN p_sort = 'preco_crescente' THEN a.price END ASC NULLS LAST,
        CASE WHEN p_sort = 'preco_decrescente' THEN a.price END DESC NULLS LAST,
        a.updated_at DESC, a.id DESC
    OFFSET p_offset
    LIMIT p_limit;
$$;

CREATE OR REPLACE FUNCTION sp_ads_report_total(
    p_company text, p_report text)
RETURNS bigint
LANGUAGE sql STABLE AS $$
    SELECT COUNT(*) FROM ads
    WHERE company_id = p_company
      AND stage = ANY (CASE p_report
            WHEN 'abertos' THEN ARRAY['fotos', 'cadastro', 'revisao']
            WHEN 'publicados' THEN ARRAY['publicado']
            WHEN 'pausados' THEN ARRAY['pausado']
            ELSE ARRAY['finalizado'] END);
$$;

-- Bulk republish queue: live publications (published/paused)
-- whose publication identity differs from the current one.
CREATE OR REPLACE FUNCTION sp_ads_republish_queue(
    p_company text, p_sort text, p_offset integer, p_limit integer)
RETURNS TABLE (
    id integer, company_id text, title text, photo_key text,
    price numeric, stock integer, sku text, barcode text,
    part_number text, oem_code text, ml_id text, stage text,
    notes text, template_version integer, template_active boolean,
    template_republished_at timestamptz, market_price numeric,
    ml_sync_status text, ml_sync_message text,
    created_at timestamptz, updated_at timestamptz,
    template_outdated boolean)
LANGUAGE sql STABLE AS $$
    SELECT a.id, a.company_id, a.title, COALESCE(a.photo_key, ''), a.price,
           a.stock, COALESCE(a.sku, ''), COALESCE(a.barcode, ''),
           COALESCE(a.part_number, ''), COALESCE(a.oem_code, ''),
           COALESCE(a.ml_id, ''), a.stage, COALESCE(a.notes, ''),
           a.template_version, a.template_active, a.template_republished_at,
           a.market_price, COALESCE(a.ml_sync_status, ''),
           COALESCE(a.ml_sync_message, ''), a.created_at, a.updated_at,
           true AS template_outdated
    FROM ads a
    CROSS JOIN settings c
    WHERE c.id = 1
      AND a.company_id = p_company
      AND a.stage IN ('publicado', 'pausado')
      AND (COALESCE(a.template_version, 1) <> c.template_version
           OR COALESCE(a.template_active, true) <> c.template_active)
    ORDER BY
        CASE WHEN p_sort = 'nome_az' THEN a.title END ASC,
        CASE WHEN p_sort = 'nome_za' THEN a.title END DESC,
        CASE WHEN p_sort = 'preco_crescente' THEN a.price END ASC NULLS LAST,
        CASE WHEN p_sort = 'preco_decrescente' THEN a.price END DESC NULLS LAST,
        a.updated_at DESC, a.id DESC
    OFFSET p_offset
    LIMIT p_limit;
$$;

CREATE OR REPLACE FUNCTION sp_ads_republish_queue_total(p_company text)
RETURNS bigint
LANGUAGE sql STABLE AS $$
    SELECT COUNT(*) FROM ads a
    CROSS JOIN settings c
    WHERE c.id = 1
      AND a.company_id = p_company
      AND a.stage IN ('publicado', 'pausado')
      AND (COALESCE(a.template_version, 1) <> c.template_version
           OR COALESCE(a.template_active, true) <> c.template_active);
$$;

CREATE OR REPLACE FUNCTION sp_ads_count_republish(p_company text)
RETURNS bigint
LANGUAGE sql STABLE AS $$
    SELECT sp_ads_republish_queue_total(p_company);
$$;

-- Bulk republish: re-stamps the selected ads with the current
-- identity and records the instant. An ad that is not
-- outdated — or does not belong to the company — is skipped and reported one by one.
CREATE OR REPLACE FUNCTION sp_ads_republish_batch(
    p_company text, p_ids integer[], p_version integer, p_active boolean,
    p_now timestamptz)
RETURNS TABLE (id integer, republished boolean, message text)
LANGUAGE plpgsql AS $$
DECLARE
    v_id integer;
    v_ad record;
BEGIN
    FOREACH v_id IN ARRAY p_ids LOOP
        SELECT * INTO v_ad FROM ads WHERE ads.id = v_id AND company_id = p_company;
        IF NOT FOUND THEN
            RETURN QUERY SELECT v_id, false, 'Anúncio não encontrado nesta conta.';
            CONTINUE;
        END IF;
        IF v_ad.stage NOT IN ('publicado', 'pausado')
           OR (COALESCE(v_ad.template_version, 1) = p_version
               AND COALESCE(v_ad.template_active, true) = p_active) THEN
            RETURN QUERY SELECT v_id, false,
                'Este anúncio já está com a identidade atual — nada para republicar.';
            CONTINUE;
        END IF;
        UPDATE ads
        SET template_version = p_version,
            template_active = p_active,
            template_republished_at = p_now,
            updated_at = p_now
        WHERE ads.id = v_id;
        RETURN QUERY SELECT v_id, true,
            'Republicado com a nova identidade (versão ' || p_version || ') — a descrição foi atualizada na publicação do Mercado Livre (simulação do MVP).';
    END LOOP;
END;
$$;

-- Price analysis: all ads of the company that have a price, with the
-- catalog/used shape and own-ad metrics the redesigned analysis needs.
DROP FUNCTION IF EXISTS sp_prices_analysis(text);
CREATE OR REPLACE FUNCTION sp_prices_analysis(p_company text)
RETURNS TABLE (
    id integer, title text, photo_key text, ml_id text, stage text,
    price numeric, market_price numeric,
    ml_sync_status text, ml_sync_message text, updated_at timestamptz,
    condition text, catalog_product_id text, catalog_listing boolean,
    visits integer, sales_count integer, published_at timestamptz,
    created_at timestamptz)
LANGUAGE sql STABLE AS $$
    SELECT id, title, COALESCE(photo_key, ''), COALESCE(ml_id, ''), stage,
           price, market_price, COALESCE(ml_sync_status, ''),
           COALESCE(ml_sync_message, ''), updated_at,
           condition, COALESCE(catalog_product_id, ''), catalog_listing,
           visits, sales_count, published_at, created_at
    FROM ads
    WHERE company_id = p_company AND price IS NOT NULL
    ORDER BY updated_at DESC, id DESC;
$$;

-- ── Companies / banner ───────────────────────────────────────────────────────────

CREATE OR REPLACE FUNCTION sp_companies_list()
RETURNS TABLE (
    id text, name text, tagline text, theme text, logo text,
    custom_logo_key text, super_user_username text,
    super_user_email text, super_user_disabled boolean,
    active boolean, inactive_reason text,
    photos_per_ad_limit integer, max_photos_limit integer,
    ai_confidence_index double precision, updated_at timestamptz,
    members text[],
    ml_requests_per_second_override double precision,
    ml_max_concurrent_override integer, plan text)
LANGUAGE sql STABLE AS $$
    SELECT l.id, l.name, l.tagline, l.theme, l.logo,
           COALESCE(l.custom_logo_key, ''), l.super_user_username,
           COALESCE(l.super_user_email, ''), l.super_user_disabled, l.active,
           COALESCE(l.inactive_reason, ''), l.photos_per_ad_limit,
           l.max_photos_limit, l.ai_confidence_index, l.updated_at,
           COALESCE((SELECT array_agg(u.username ORDER BY u.username)
                     FROM user_permissions u WHERE u.company_id = l.id),
                    ARRAY[]::text[]) AS members,
           l.ml_requests_per_second_override,
           l.ml_max_concurrent_override, l.plan
    FROM companies l
    ORDER BY l.id;
$$;

CREATE OR REPLACE FUNCTION sp_company_get(p_id text)
RETURNS SETOF companies
LANGUAGE sql STABLE AS $$
    SELECT id, name, tagline, theme, logo, COALESCE(custom_logo_key, ''),
           super_user_username, COALESCE(super_user_email, ''),
           super_user_disabled, active, COALESCE(inactive_reason, ''),
           photos_per_ad_limit, max_photos_limit, ai_confidence_index,
           updated_at, ml_requests_per_second_override,
           ml_max_concurrent_override, plan
    FROM companies WHERE id = p_id;
$$;

-- ── Users / permissions / credentials ─────────────────────────────────────

DROP FUNCTION IF EXISTS sp_users_list(text);
CREATE OR REPLACE FUNCTION sp_users_list(p_company text)
RETURNS SETOF user_permissions
LANGUAGE sql STABLE AS $$
    SELECT id, company_id, username, COALESCE(email, ''),
           can_create_ads, can_publish_ads, can_change_price,
           can_edit_identity, can_edit_banner, can_edit_margin,
           can_edit_photo_limit, can_edit_ai_index, can_validate_price,
           can_view_reports, updated_at,
           can_answer_questions, can_use_answer_suggestion,
           can_connect_mercado_livre,
           can_use_barcode_lookup, can_use_catalog_dispute,
           can_use_ai_photo, connection_method, second_factor
    FROM user_permissions WHERE company_id = p_company ORDER BY username;
$$;

CREATE OR REPLACE FUNCTION sp_credential_get(p_username text)
RETURNS SETOF credentials
LANGUAGE sql STABLE AS $$
    SELECT id, username, COALESCE(company_id, ''), role, password_hash,
           updated_at
    FROM credentials WHERE username = p_username;
$$;

CREATE OR REPLACE FUNCTION sp_credential_requests_list()
RETURNS SETOF credential_requests
LANGUAGE sql STABLE AS $$
    SELECT id, company_id, username, type, COALESCE(new_username, ''),
           status, created_at
    FROM credential_requests ORDER BY created_at DESC;
$$;

-- ── Settings ────────────────────────────────────────────────────────────

CREATE OR REPLACE FUNCTION sp_settings_get()
RETURNS SETOF settings
LANGUAGE sql STABLE AS $$
    SELECT id, initial_registration_field, appearance, template_active,
           COALESCE(template_html, ''), template_version, sale_fee_percent,
           items_per_page, items_per_page_prices, items_per_page_reports,
           items_per_page_republish, updated_at, items_per_page_catalog,
           ml_requests_per_second_per_company,
           ml_max_concurrent_per_company, ml_max_concurrent_requests,
           identity_version
    FROM settings WHERE id = 1;
$$;

-- ── Lookup catalog (lookup by SKU / barcode) ───────────────

CREATE OR REPLACE FUNCTION sp_catalog_search(p_mode text, p_code text)
RETURNS SETOF catalog_lookup
LANGUAGE sql STABLE AS $$
    SELECT id, sku, barcode, title, vehicle, years, side, condition,
           part_number, oem, price, stock, COALESCE(photo_key, '')
    FROM catalog_lookup
    WHERE (p_mode = 'sku' AND sku = p_code)
       OR (p_mode = 'foto' AND photo_key = p_code)
       OR (p_mode <> 'sku' AND p_mode <> 'foto' AND barcode = p_code)
    LIMIT 1;
$$;

-- ── Files (the backend serves them; the front never writes) ─────────────────────────

CREATE OR REPLACE FUNCTION sp_file_get(p_key text)
RETURNS SETOF files
LANGUAGE sql STABLE AS $$
    SELECT * FROM files WHERE key = p_key;
$$;

-- ── Platform counts (status / integration screen) ───────────────────

CREATE OR REPLACE FUNCTION sp_counts()
RETURNS TABLE (
    companies bigint, users bigint, credentials bigint, ads bigint,
    requests bigint, catalog_items bigint, files bigint)
LANGUAGE sql STABLE AS $$
    SELECT (SELECT COUNT(*) FROM companies),
           (SELECT COUNT(*) FROM user_permissions),
           (SELECT COUNT(*) FROM credentials),
           (SELECT COUNT(*) FROM ads),
           (SELECT COUNT(*) FROM credential_requests),
           (SELECT COUNT(*) FROM catalog_lookup),
           (SELECT COUNT(*) FROM files);
$$;

-- ── Ads: commands ──────────────────────────────────────────────────────

DROP PROCEDURE IF EXISTS sp_ad_create(
    integer, text, text, text, numeric, integer, text, text, text,
    text, text, text, text, timestamptz, timestamptz);
CREATE OR REPLACE PROCEDURE sp_ad_create(
    INOUT p_id integer,
    p_company text, p_title text, p_photo_key text, p_price numeric,
    p_stock integer, p_sku text, p_barcode text,
    p_part_number text, p_oem_code text, p_ml_id text,
    p_stage text, p_notes text,
    p_created_at timestamptz, p_updated_at timestamptz,
    p_condition text, p_catalog_product_id text,
    p_catalog_listing boolean)
LANGUAGE plpgsql AS $$
BEGIN
    INSERT INTO ads (
        company_id, title, photo_key, price, stock, sku, barcode,
        part_number, oem_code, ml_id, stage, notes,
        created_at, updated_at,
        condition, catalog_product_id, catalog_listing, published_at)
    VALUES (
        p_company, p_title, p_photo_key, p_price, p_stock, p_sku,
        p_barcode, p_part_number, p_oem_code, p_ml_id,
        p_stage, p_notes, p_created_at, p_updated_at,
        COALESCE(NULLIF(p_condition, ''), 'novo'),
        NULLIF(p_catalog_product_id, ''),
        COALESCE(p_catalog_listing, false),
        CASE WHEN p_stage = 'publicado' THEN p_created_at END)
    RETURNING id INTO p_id;
END;
$$;

-- Full-row update: the repository reads the entity, the service
-- applies only the sent fields, and the repository writes the whole row.
DROP PROCEDURE IF EXISTS sp_ad_update(
    integer, text, text, text, numeric, integer, text, text, text,
    text, text, text, text, integer, boolean, timestamptz, numeric,
    text, text, timestamptz);
CREATE OR REPLACE PROCEDURE sp_ad_update(
    p_id integer,
    p_company text, p_title text, p_photo_key text, p_price numeric,
    p_stock integer, p_sku text, p_barcode text,
    p_part_number text, p_oem_code text, p_ml_id text,
    p_stage text, p_notes text,
    p_template_version integer, p_template_active boolean,
    p_template_republished_at timestamptz, p_market_price numeric,
    p_ml_sync_status text, p_ml_sync_message text,
    p_updated_at timestamptz,
    p_condition text, p_catalog_product_id text,
    p_catalog_listing boolean, p_published_at timestamptz)
LANGUAGE plpgsql AS $$
BEGIN
    UPDATE ads SET
        company_id = p_company, title = p_title, photo_key = p_photo_key,
        price = p_price, stock = p_stock, sku = p_sku,
        barcode = p_barcode, part_number = p_part_number,
        oem_code = p_oem_code, ml_id = p_ml_id, stage = p_stage,
        notes = p_notes,
        template_version = p_template_version,
        template_active = p_template_active,
        template_republished_at = p_template_republished_at,
        market_price = p_market_price,
        ml_sync_status = p_ml_sync_status,
        ml_sync_message = p_ml_sync_message,
        updated_at = p_updated_at,
        condition = COALESCE(NULLIF(p_condition, ''), condition),
        catalog_product_id = NULLIF(p_catalog_product_id, ''),
        catalog_listing = COALESCE(p_catalog_listing, catalog_listing),
        published_at = COALESCE(p_published_at, published_at)
    WHERE id = p_id;
END;
$$;

CREATE OR REPLACE PROCEDURE sp_ad_delete(p_id integer)
LANGUAGE sql AS $$
    DELETE FROM ads WHERE id = p_id;
$$;

-- Market price assigned by the price catalog (price analysis).
CREATE OR REPLACE PROCEDURE sp_ad_set_market_price(
    p_id integer, p_market_price numeric)
LANGUAGE sql AS $$
    UPDATE ads SET market_price = p_market_price WHERE id = p_id;
$$;

-- Price correction: new price + the (re)publish result on ML.
CREATE OR REPLACE PROCEDURE sp_ad_set_price(
    p_id integer, p_price numeric,
    p_ml_sync_status text, p_ml_sync_message text,
    p_updated_at timestamptz)
LANGUAGE sql AS $$
    UPDATE ads SET
        price = p_price,
        ml_sync_status = p_ml_sync_status,
        ml_sync_message = p_ml_sync_message,
        updated_at = p_updated_at
    WHERE id = p_id;
$$;

-- ── Companies: commands ─────────────────────────────────────────────────────────

-- Full-row update of the company (same pattern as the ad).
CREATE OR REPLACE PROCEDURE sp_company_update(
    p_id text, p_name text, p_tagline text, p_theme text, p_logo text,
    p_custom_logo_key text, p_super_user_username text, p_super_user_email text,
    p_super_user_disabled boolean, p_active boolean, p_inactive_reason text,
    p_photos_per_ad_limit integer, p_max_photos_limit integer, p_ai_confidence_index double precision,
    p_updated_at timestamptz,
    p_ml_requests_per_second_override double precision,
    p_ml_max_concurrent_override integer, p_plan text)
LANGUAGE plpgsql AS $$
BEGIN
    UPDATE companies SET
        name = p_name, tagline = p_tagline, theme = p_theme, logo = p_logo,
        custom_logo_key = p_custom_logo_key,
        super_user_username = p_super_user_username,
        super_user_email = p_super_user_email,
        super_user_disabled = p_super_user_disabled,
        active = p_active, inactive_reason = p_inactive_reason,
        photos_per_ad_limit = p_photos_per_ad_limit,
        max_photos_limit = p_max_photos_limit,
        ai_confidence_index = p_ai_confidence_index,
        ml_requests_per_second_override =
            p_ml_requests_per_second_override,
        ml_max_concurrent_override = p_ml_max_concurrent_override,
        plan = COALESCE(NULLIF(p_plan, ''), plan),
        updated_at = p_updated_at
    WHERE id = p_id;
END;
$$;

-- Changing the super user deletes the company's common users (MVP rule).
CREATE OR REPLACE PROCEDURE sp_company_delete_permissions(p_company text)
LANGUAGE sql AS $$
    DELETE FROM user_permissions WHERE company_id = p_company;
$$;

-- ── Users / permissions / credentials: commands ───────────────────────────

DROP PROCEDURE IF EXISTS sp_permission_save(
    text, text, text, boolean, boolean, boolean, boolean, boolean,
    boolean, boolean, boolean, boolean, boolean, timestamptz);
CREATE OR REPLACE PROCEDURE sp_permission_save(
    p_company text, p_username text, p_email text,
    p_create_ads boolean, p_publish_ads boolean, p_change_price boolean,
    p_edit_identity boolean, p_edit_banner boolean,
    p_edit_margin boolean, p_edit_photo_limit boolean,
    p_edit_ai_index boolean, p_validate_price boolean,
    p_view_reports boolean, p_answer_questions boolean,
    p_use_answer_suggestion boolean, p_connect_mercado_livre boolean,
    p_use_barcode_lookup boolean, p_use_catalog_dispute boolean,
    p_use_ai_photo boolean, p_connection_method text,
    p_second_factor text, p_updated_at timestamptz)
LANGUAGE plpgsql AS $$
BEGIN
    INSERT INTO user_permissions (
        company_id, username, email, can_create_ads, can_publish_ads,
        can_change_price, can_edit_identity, can_edit_banner, can_edit_margin,
        can_edit_photo_limit, can_edit_ai_index, can_validate_price,
        can_view_reports, can_answer_questions,
        can_use_answer_suggestion, can_connect_mercado_livre,
        can_use_barcode_lookup, can_use_catalog_dispute,
        can_use_ai_photo, connection_method, second_factor, updated_at)
    VALUES (
        p_company, p_username, p_email, p_create_ads, p_publish_ads,
        p_change_price, p_edit_identity, p_edit_banner,
        p_edit_margin, p_edit_photo_limit, p_edit_ai_index,
        p_validate_price, p_view_reports, p_answer_questions,
        p_use_answer_suggestion, p_connect_mercado_livre,
        p_use_barcode_lookup, p_use_catalog_dispute, p_use_ai_photo,
        COALESCE(NULLIF(p_connection_method, ''), 'password'),
        COALESCE(NULLIF(p_second_factor, ''), 'none'), p_updated_at)
    ON CONFLICT (company_id, username) DO UPDATE SET
        email = EXCLUDED.email,
        can_create_ads = EXCLUDED.can_create_ads,
        can_publish_ads = EXCLUDED.can_publish_ads,
        can_change_price = EXCLUDED.can_change_price,
        can_edit_identity = EXCLUDED.can_edit_identity,
        can_edit_banner = EXCLUDED.can_edit_banner,
        can_edit_margin = EXCLUDED.can_edit_margin,
        can_edit_photo_limit = EXCLUDED.can_edit_photo_limit,
        can_edit_ai_index = EXCLUDED.can_edit_ai_index,
        can_validate_price = EXCLUDED.can_validate_price,
        can_view_reports = EXCLUDED.can_view_reports,
        can_answer_questions = EXCLUDED.can_answer_questions,
        can_use_answer_suggestion = EXCLUDED.can_use_answer_suggestion,
        can_connect_mercado_livre = EXCLUDED.can_connect_mercado_livre,
        can_use_barcode_lookup = EXCLUDED.can_use_barcode_lookup,
        can_use_catalog_dispute = EXCLUDED.can_use_catalog_dispute,
        can_use_ai_photo = EXCLUDED.can_use_ai_photo,
        connection_method = EXCLUDED.connection_method,
        second_factor = EXCLUDED.second_factor,
        updated_at = EXCLUDED.updated_at;
END;
$$;

-- Cascade: if the SUPER USER lost a permission, everyone they granted
-- loses it too (nobody keeps a permission the granter does not have).
CREATE OR REPLACE PROCEDURE sp_permission_cascade_super_user(
    p_company text, p_username text)
LANGUAGE plpgsql AS $$
DECLARE
    v record;
BEGIN
    SELECT * INTO v FROM user_permissions
    WHERE company_id = p_company AND username = p_username;
    IF NOT FOUND THEN RETURN; END IF;
    UPDATE user_permissions SET
        can_create_ads = can_create_ads AND v.can_create_ads,
        can_publish_ads = can_publish_ads AND v.can_publish_ads,
        can_change_price = can_change_price AND v.can_change_price,
        can_edit_identity = can_edit_identity AND v.can_edit_identity,
        can_edit_banner = can_edit_banner AND v.can_edit_banner,
        can_edit_margin = can_edit_margin AND v.can_edit_margin,
        can_edit_photo_limit = can_edit_photo_limit AND v.can_edit_photo_limit,
        can_edit_ai_index = can_edit_ai_index AND v.can_edit_ai_index,
        can_validate_price = can_validate_price AND v.can_validate_price,
        can_view_reports = can_view_reports AND v.can_view_reports,
        can_answer_questions = can_answer_questions AND v.can_answer_questions,
        can_use_answer_suggestion =
            can_use_answer_suggestion AND v.can_use_answer_suggestion,
        can_connect_mercado_livre =
            can_connect_mercado_livre AND v.can_connect_mercado_livre,
        can_use_barcode_lookup =
            can_use_barcode_lookup AND v.can_use_barcode_lookup,
        can_use_catalog_dispute =
            can_use_catalog_dispute AND v.can_use_catalog_dispute,
        can_use_ai_photo = can_use_ai_photo AND v.can_use_ai_photo
    WHERE company_id = p_company AND username <> p_username;
END;
$$;

-- Creates the credential or replaces the hash (generated password). The plain-text password
-- never reaches the database: only the hash (see SenhaService in the backend).
CREATE OR REPLACE PROCEDURE sp_credential_save(
    p_username text, p_company_id text, p_role text, p_password_hash text,
    p_updated_at timestamptz)
LANGUAGE plpgsql AS $$
BEGIN
    INSERT INTO credentials (username, company_id, role, password_hash, updated_at)
    VALUES (p_username, p_company_id, p_role, p_password_hash, p_updated_at)
    ON CONFLICT (username) DO UPDATE SET
        company_id = EXCLUDED.company_id,
        role = EXCLUDED.role,
        password_hash = EXCLUDED.password_hash,
        updated_at = EXCLUDED.updated_at;
END;
$$;

-- Approved login change: renames the credential and the permissions.
CREATE OR REPLACE PROCEDURE sp_credential_rename(
    p_old_username text, p_new_username text)
LANGUAGE plpgsql AS $$
BEGIN
    UPDATE credentials SET username = p_new_username
    WHERE username = p_old_username;
    UPDATE user_permissions SET username = p_new_username
    WHERE username = p_old_username;
END;
$$;

-- ── Settings: commands ─────────────────────────────────────────────────

CREATE OR REPLACE PROCEDURE sp_settings_ensure()
LANGUAGE sql AS $$
    INSERT INTO settings (
        id, initial_registration_field, appearance, template_active,
        template_html, template_version, sale_fee_percent,
        items_per_page, items_per_page_prices,
        items_per_page_reports, items_per_page_republish,
        updated_at, items_per_page_catalog)
    VALUES (
        1, 'fotos', 'preto', true, NULL, 1, 17,
        10, 10, 10, 10, now(), 5)
    ON CONFLICT (id) DO NOTHING;
$$;

-- Full-row update of the single row (id = 1). The identity version rule
-- (bump template_version when the HTML or the toggle changes)
-- lives in the SERVICE — the procedure only writes.
CREATE OR REPLACE PROCEDURE sp_settings_update(
    p_initial_field text, p_appearance text,
    p_template_active boolean, p_template_html text, p_template_version integer,
    p_sale_fee_percent numeric,
    p_items_per_page integer, p_items_per_page_prices integer,
    p_items_per_page_reports integer, p_items_per_page_republish integer,
    p_items_per_page_catalog integer, p_updated_at timestamptz,
    p_ml_requests_per_second_per_company double precision,
    p_ml_max_concurrent_per_company integer,
    p_ml_max_concurrent_requests integer)
LANGUAGE plpgsql AS $$
BEGIN
    CALL sp_settings_ensure();
    UPDATE settings SET
        initial_registration_field = p_initial_field,
        appearance = p_appearance,
        template_active = p_template_active,
        template_html = p_template_html,
        template_version = p_template_version,
        sale_fee_percent = p_sale_fee_percent,
        items_per_page = p_items_per_page,
        items_per_page_prices = p_items_per_page_prices,
        items_per_page_reports = p_items_per_page_reports,
        items_per_page_republish = p_items_per_page_republish,
        items_per_page_catalog = p_items_per_page_catalog,
        ml_requests_per_second_per_company =
            p_ml_requests_per_second_per_company,
        ml_max_concurrent_per_company = p_ml_max_concurrent_per_company,
        ml_max_concurrent_requests = p_ml_max_concurrent_requests,
        updated_at = p_updated_at
    WHERE id = 1;
END;
$$;

-- ── Credential requests: commands ────────────────────────────────────

CREATE OR REPLACE PROCEDURE sp_credential_request_create(
    INOUT p_id integer,
    p_company text, p_username text, p_type text, p_new_username text,
    p_status text, p_created_at timestamptz)
LANGUAGE plpgsql AS $$
BEGIN
    INSERT INTO credential_requests (
        company_id, username, type, new_username, status, created_at)
    VALUES (p_company, p_username, p_type, p_new_username, p_status, p_created_at)
    RETURNING id INTO p_id;
END;
$$;

CREATE OR REPLACE PROCEDURE sp_credential_request_resolve(
    p_id integer, p_status text, p_username text)
LANGUAGE sql AS $$
    UPDATE credential_requests
    SET status = p_status, username = p_username
    WHERE id = p_id;
$$;

-- ── Files: command ────────────────────────────────────────────────────────

CREATE OR REPLACE PROCEDURE sp_file_save(
    p_key text, p_mime text, p_base64 text, p_updated_at timestamptz)
LANGUAGE plpgsql AS $$
BEGIN
    INSERT INTO files (key, mime_type, content_base64, updated_at)
    VALUES (p_key, p_mime, p_base64, p_updated_at)
    ON CONFLICT (key) DO UPDATE SET
        mime_type = EXCLUDED.mime_type,
        content_base64 = EXCLUDED.content_base64,
        updated_at = EXCLUDED.updated_at;
END;
$$;

-- ── Mercado Livre integration MVP: questions, competition, diagnostics ──────
-- The local/mock integration and the real API write through these same
-- routines; switching UseLocalIntegration changes the caller, not the SQL.

CREATE OR REPLACE FUNCTION sp_ads_for_sync(p_company text)
RETURNS TABLE (
    id integer, company_id text, title text, ml_id text, stage text,
    price numeric, condition text, catalog_product_id text,
    catalog_listing boolean, visits integer, sales_count integer,
    published_at timestamptz, created_at timestamptz)
LANGUAGE sql STABLE AS $$
    SELECT id, company_id, title, COALESCE(ml_id, ''), stage,
           COALESCE(price, 0), condition, COALESCE(catalog_product_id, ''),
           catalog_listing, visits, sales_count, published_at, created_at
    FROM ads
    WHERE company_id = p_company AND stage IN ('publicado', 'pausado')
    ORDER BY id;
$$;

CREATE OR REPLACE PROCEDURE sp_ad_set_metrics(
    p_id integer, p_visits integer, p_sales_count integer)
LANGUAGE sql AS $$
    UPDATE ads SET visits = p_visits, sales_count = p_sales_count
    WHERE id = p_id;
$$;

CREATE OR REPLACE PROCEDURE sp_question_upsert(
    p_company text, p_ad_id integer, p_ml_question_id text,
    p_buyer text, p_text text, p_status text,
    p_created_at timestamptz, p_updated_at timestamptz)
LANGUAGE plpgsql AS $$
BEGIN
    INSERT INTO ad_questions (
        company_id, ad_id, ml_question_id, buyer_username,
        question_text, status, created_at, updated_at)
    VALUES (p_company, p_ad_id, p_ml_question_id, p_buyer,
            p_text, p_status, p_created_at, p_updated_at)
    ON CONFLICT (ml_question_id) DO UPDATE SET
        question_text = EXCLUDED.question_text,
        buyer_username = EXCLUDED.buyer_username,
        status = EXCLUDED.status,
        updated_at = EXCLUDED.updated_at;
END;
$$;

CREATE OR REPLACE FUNCTION sp_questions_list(
    p_company text, p_status text, p_offset integer, p_limit integer)
RETURNS TABLE (
    id integer, company_id text, ad_id integer, ad_title text,
    photo_key text, ml_question_id text, buyer_username text,
    question_text text, status text, created_at timestamptz,
    updated_at timestamptz, answer_text text, answered_by text,
    answer_source text, answered_at timestamptz)
LANGUAGE sql STABLE AS $$
    SELECT q.id, q.company_id, q.ad_id, a.title, COALESCE(a.photo_key, ''),
           q.ml_question_id, q.buyer_username, q.question_text, q.status,
           q.created_at, q.updated_at,
           COALESCE(ans.answer_text, ''), COALESCE(ans.answered_by, ''),
           COALESCE(ans.source, ''), ans.created_at
    FROM ad_questions q
    JOIN ads a ON a.id = q.ad_id
    LEFT JOIN LATERAL (
        SELECT answer_text, answered_by, source, created_at
        FROM ad_question_answers
        WHERE question_id = q.id
        ORDER BY created_at DESC, id DESC LIMIT 1
    ) ans ON true
    WHERE q.company_id = p_company
      AND (p_status IS NULL OR p_status = '' OR q.status = p_status)
    ORDER BY (q.status = 'pending') DESC, q.created_at DESC
    OFFSET p_offset LIMIT p_limit;
$$;

CREATE OR REPLACE FUNCTION sp_questions_counts(p_company text, p_status text)
RETURNS TABLE (total bigint, pending bigint)
LANGUAGE sql STABLE AS $$
    SELECT
        (SELECT COUNT(*) FROM ad_questions
         WHERE company_id = p_company
           AND (p_status IS NULL OR p_status = '' OR status = p_status)),
        (SELECT COUNT(*) FROM ad_questions
         WHERE company_id = p_company AND status = 'pending');
$$;

CREATE OR REPLACE FUNCTION sp_question_get(p_id integer)
RETURNS TABLE (
    id integer, company_id text, ad_id integer, ad_title text,
    photo_key text, ml_question_id text, buyer_username text,
    question_text text, status text, created_at timestamptz,
    updated_at timestamptz, answer_text text, answered_by text,
    answer_source text, answered_at timestamptz)
LANGUAGE sql STABLE AS $$
    SELECT q.id, q.company_id, q.ad_id, a.title, COALESCE(a.photo_key, ''),
           q.ml_question_id, q.buyer_username, q.question_text, q.status,
           q.created_at, q.updated_at,
           COALESCE(ans.answer_text, ''), COALESCE(ans.answered_by, ''),
           COALESCE(ans.source, ''), ans.created_at
    FROM ad_questions q
    JOIN ads a ON a.id = q.ad_id
    LEFT JOIN LATERAL (
        SELECT answer_text, answered_by, source, created_at
        FROM ad_question_answers
        WHERE question_id = q.id
        ORDER BY created_at DESC, id DESC LIMIT 1
    ) ans ON true
    WHERE q.id = p_id;
$$;

-- Conversation history: same ad, same buyer (empty buyer = whole ad).
CREATE OR REPLACE FUNCTION sp_questions_history(
    p_company text, p_ad_id integer, p_buyer text)
RETURNS TABLE (
    id integer, company_id text, ad_id integer, ad_title text,
    photo_key text, ml_question_id text, buyer_username text,
    question_text text, status text, created_at timestamptz,
    updated_at timestamptz, answer_text text, answered_by text,
    answer_source text, answered_at timestamptz)
LANGUAGE sql STABLE AS $$
    SELECT q.id, q.company_id, q.ad_id, a.title, COALESCE(a.photo_key, ''),
           q.ml_question_id, q.buyer_username, q.question_text, q.status,
           q.created_at, q.updated_at,
           COALESCE(ans.answer_text, ''), COALESCE(ans.answered_by, ''),
           COALESCE(ans.source, ''), ans.created_at
    FROM ad_questions q
    JOIN ads a ON a.id = q.ad_id
    LEFT JOIN LATERAL (
        SELECT answer_text, answered_by, source, created_at
        FROM ad_question_answers
        WHERE question_id = q.id
        ORDER BY created_at DESC, id DESC LIMIT 1
    ) ans ON true
    WHERE q.company_id = p_company AND q.ad_id = p_ad_id
      AND (p_buyer IS NULL OR p_buyer = '' OR q.buyer_username = p_buyer)
    ORDER BY q.created_at ASC;
$$;

CREATE OR REPLACE FUNCTION sp_questions_count_by_ad(p_ad_id integer)
RETURNS bigint
LANGUAGE sql STABLE AS $$
    SELECT COUNT(*) FROM ad_questions WHERE ad_id = p_ad_id;
$$;

CREATE OR REPLACE PROCEDURE sp_question_answer_create(
    INOUT p_id integer,
    p_question_id integer, p_answer_text text, p_answered_by text,
    p_source text, p_created_at timestamptz)
LANGUAGE plpgsql AS $$
BEGIN
    INSERT INTO ad_question_answers (
        question_id, answer_text, answered_by, source, created_at)
    VALUES (p_question_id, p_answer_text, p_answered_by, p_source,
            p_created_at)
    RETURNING id INTO p_id;
    UPDATE ad_questions
    SET status = 'answered', updated_at = p_created_at
    WHERE id = p_question_id;
END;
$$;

CREATE OR REPLACE PROCEDURE sp_competition_reading_create(
    p_company text, p_ad_id integer, p_catalog_product_id text,
    p_status text, p_price_to_win numeric, p_current_price numeric,
    p_visit_share double precision, p_competitors integer,
    p_boosts text, p_winner_seller text, p_winner_price numeric,
    p_read_at timestamptz)
LANGUAGE sql AS $$
    INSERT INTO competition_readings (
        company_id, ad_id, catalog_product_id, status, price_to_win,
        current_price, visit_share, competitors_sharing_first_place,
        boosts, winner_seller, winner_price, read_at)
    VALUES (p_company, p_ad_id, p_catalog_product_id, p_status,
            p_price_to_win, p_current_price, p_visit_share, p_competitors,
            p_boosts, p_winner_seller, p_winner_price, p_read_at);
$$;

CREATE OR REPLACE FUNCTION sp_competition_latest(p_company text)
RETURNS SETOF competition_readings
LANGUAGE sql STABLE AS $$
    SELECT DISTINCT ON (ad_id) *
    FROM competition_readings
    WHERE company_id = p_company
    ORDER BY ad_id, read_at DESC, id DESC;
$$;

CREATE OR REPLACE PROCEDURE sp_price_diagnostic_replace(
    p_company text, p_ad_id integer, p_kind text, p_severity text,
    p_reason text, p_suggested_price numeric, p_created_at timestamptz)
LANGUAGE plpgsql AS $$
BEGIN
    INSERT INTO price_diagnostics (
        company_id, ad_id, kind, severity, reason, suggested_price,
        created_at)
    VALUES (p_company, p_ad_id, p_kind, p_severity, p_reason,
            p_suggested_price, p_created_at)
    ON CONFLICT (company_id, ad_id) DO UPDATE SET
        kind = EXCLUDED.kind,
        severity = EXCLUDED.severity,
        reason = EXCLUDED.reason,
        suggested_price = EXCLUDED.suggested_price,
        created_at = EXCLUDED.created_at;
END;
$$;

CREATE OR REPLACE FUNCTION sp_price_diagnostics_list(p_company text)
RETURNS SETOF price_diagnostics
LANGUAGE sql STABLE AS $$
    SELECT * FROM price_diagnostics
    WHERE company_id = p_company
    ORDER BY ad_id;
$$;

CREATE OR REPLACE FUNCTION sp_user_preference_get(
    p_company text, p_username text, p_key text)
RETURNS text
LANGUAGE sql STABLE AS $$
    SELECT COALESCE((
        SELECT preference_value FROM user_preferences
        WHERE company_id = p_company AND username = p_username
          AND preference_key = p_key), '');
$$;

CREATE OR REPLACE PROCEDURE sp_user_preference_set(
    p_company text, p_username text, p_key text, p_value text,
    p_updated_at timestamptz)
LANGUAGE plpgsql AS $$
BEGIN
    INSERT INTO user_preferences (
        company_id, username, preference_key, preference_value, updated_at)
    VALUES (p_company, p_username, p_key, p_value, p_updated_at)
    ON CONFLICT (company_id, username, preference_key) DO UPDATE SET
        preference_value = EXCLUDED.preference_value,
        updated_at = EXCLUDED.updated_at;
END;
$$;

-- Local/mock demo scenarios, so an existing database (seed already ran)
-- also gets catalog winning/losing ads, used ads stuck with visits and
-- questions, and pending/answered questions. Idempotent: ad scenarios
-- only touch ads still without metrics; grants and questions only run
-- while there are no questions at all. ONLY the local integration
-- calls this — never with the real API.
CREATE OR REPLACE PROCEDURE sp_ml_local_seed_demo()
LANGUAGE plpgsql AS $$
DECLARE
    v_ad integer;
BEGIN
    -- Internal lookup entries for the four NEW catalog/buy-box demo
    -- products, so the quick registration step 1 returns the same
    -- product whose catalog sheet step 2 searches (titles match the
    -- local sheets). Existing databases get them here, idempotently,
    -- without destroying the volume.
    INSERT INTO catalog_lookup (sku, barcode, title, vehicle, years,
        side, condition, part_number, oem, price, stock, photo_key)
    SELECT v.sku, v.barcode, v.title, v.vehicle, v.years, v.side,
           v.condition, v.part_number, v.oem, v.price, v.stock, v.photo_key
    FROM (VALUES
        ('AMT-TRS-MNR', '7896006006062',
         'Amortecedor Traseiro Monroe Onix / Prisma 2013 a 2019',
         'Chevrolet Onix / Prisma', '2013 a 2019', 'Não se aplica',
         'Novo', 'MONROE-ONIX-TR', 'Monroe MONROE-ONIX-TR',
         259.9, 7, 'amortecedor'),
        ('BAT-BSH-60D', '7894004004048',
         'Bateria Bosch S6X 60D 12V 60Ah Livre de Manutenção',
         'Universal', '—', 'Não se aplica',
         'Novo', 'S6X60D', 'Bosch S6X 60D', 549.9, 10, 'bateria'),
        ('PST-FRT-JG4', '7892002002024',
         'Pastilha de Freio Dianteira — jogo com 4 peças',
         'Aplicação universal (conferir na descrição)', '—',
         'Não se aplica', 'Novo', 'N-1234', 'Cobreq N-1234',
         119.9, 30, 'pastilha'),
        ('BMB-UNV-3BAR', '7893003003031',
         'Bomba de Combustível Elétrica Universal 3 Bar',
         'Universal', '—', 'Não se aplica',
         'Novo', '0580454001', 'OEM Bosch 0580454001',
         189.9, 20, 'bomba')
    ) AS v(sku, barcode, title, vehicle, years, side, condition,
           part_number, oem, price, stock, photo_key)
    WHERE NOT EXISTS (
        SELECT 1 FROM catalog_lookup c WHERE c.sku = v.sku);

    -- Catalog ads (new): losing, winning, sharing first place, listed.
    UPDATE ads SET condition = 'novo', catalog_listing = true,
        catalog_product_id = 'MLB-CATALOG-MONROE-ONIX',
        visits = 1240, sales_count = 18,
        published_at = now() - interval '40 days'
    WHERE company_id = 'uniao' AND sku = 'AMT-TRS-MNR' AND visits = 0;
    UPDATE ads SET condition = 'novo', catalog_listing = true,
        catalog_product_id = 'MLB-CATALOG-BATERIA-BOSCH-60',
        visits = 980, sales_count = 31,
        published_at = now() - interval '55 days'
    WHERE company_id = 'uniao' AND sku = 'BAT-BSH-60D' AND visits = 0;
    UPDATE ads SET condition = 'novo', catalog_listing = true,
        catalog_product_id = 'MLB-CATALOG-PASTILHA-FREIO',
        visits = 640, sales_count = 22,
        published_at = now() - interval '30 days'
    WHERE company_id = 'uniao' AND sku = 'PST-FRT-JG4' AND visits = 0;
    UPDATE ads SET condition = 'novo', catalog_listing = true,
        catalog_product_id = 'MLB-CATALOG-BOMBA-UNIVERSAL',
        visits = 150, sales_count = 1,
        published_at = now() - interval '18 days'
    WHERE company_id = 'uniao' AND sku = 'BMB-UNV-3BAR' AND visits = 0;
    -- Used ads stuck: many visits and questions, zero sales.
    UPDATE ads SET condition = 'usado', catalog_listing = false,
        visits = 480, sales_count = 0,
        published_at = now() - interval '32 days'
    WHERE company_id = 'uniao' AND sku = 'ALT-130A-SON' AND visits = 0;
    UPDATE ads SET condition = 'usado', catalog_listing = false,
        visits = 690, sales_count = 0,
        published_at = now() - interval '47 days'
    WHERE company_id = 'uniao' AND sku = 'AMT-DNT-CFP' AND visits = 0;
    UPDATE ads SET condition = 'usado', catalog_listing = false,
        visits = 210, sales_count = 0,
        published_at = now() - interval '21 days'
    WHERE company_id = 'uniao' AND sku = 'FAR-MC-LD' AND visits = 0;
    -- Standalone new ad selling normally (control case).
    UPDATE ads SET condition = 'novo', catalog_listing = false,
        visits = 95, sales_count = 2,
        published_at = now() - interval '12 days'
    WHERE company_id = 'uniao' AND sku = 'BMB-FLX-BSH' AND visits = 0;

    IF NOT EXISTS (SELECT 1 FROM ad_questions) THEN
        -- Super users start able to answer and use the AI suggestion;
        -- they grant the same to their users (cascade rule applies).
        UPDATE user_permissions
        SET can_answer_questions = true, can_use_answer_suggestion = true
        WHERE (company_id = 'uniao' AND username = 'otavio')
           OR (company_id = 'istranhu' AND username = 'douglas');

        SELECT id INTO v_ad FROM ads
        WHERE company_id = 'uniao' AND sku = 'ALT-130A-SON' LIMIT 1;
        IF v_ad IS NOT NULL THEN
            INSERT INTO ad_questions (company_id, ad_id, ml_question_id,
                buyer_username, question_text, status, created_at, updated_at)
            VALUES
              ('uniao', v_ad, 'LOCAL-Q-1001', 'comprador_marcio',
               'Serve no Sonata 2008? O alternador é original ou recondicionado?',
               'pending', now() - interval '2 days', now() - interval '2 days'),
              ('uniao', v_ad, 'LOCAL-Q-1002', 'oficina_do_ze',
               'Faz desconto se eu buscar na loja? Preciso pra hoje.',
               'pending', now() - interval '1 day', now() - interval '1 day'),
              ('uniao', v_ad, 'LOCAL-Q-1003', 'comprador_marcio',
               'Tem garantia? Quanto tempo?',
               'pending', now() - interval '5 hours', now() - interval '5 hours')
            ON CONFLICT (ml_question_id) DO NOTHING;
        END IF;

        SELECT id INTO v_ad FROM ads
        WHERE company_id = 'uniao' AND sku = 'AMT-DNT-CFP' LIMIT 1;
        IF v_ad IS NOT NULL THEN
            INSERT INTO ad_questions (company_id, ad_id, ml_question_id,
                buyer_username, question_text, status, created_at, updated_at)
            VALUES
              ('uniao', v_ad, 'LOCAL-Q-2001', 'gol_g5_2011',
               'É o dianteiro esquerdo ou direito? Vende o par?',
               'pending', now() - interval '3 days', now() - interval '3 days'),
              ('uniao', v_ad, 'LOCAL-Q-2002', 'gol_g5_2011',
               'O frete pra Campinas fica quanto?',
               'pending', now() - interval '2 days', now() - interval '2 days')
            ON CONFLICT (ml_question_id) DO NOTHING;
        END IF;

        SELECT id INTO v_ad FROM ads
        WHERE company_id = 'uniao' AND sku = 'AMT-TRS-MNR' LIMIT 1;
        IF v_ad IS NOT NULL THEN
            INSERT INTO ad_questions (company_id, ad_id, ml_question_id,
                buyer_username, question_text, status, created_at, updated_at)
            VALUES
              ('uniao', v_ad, 'LOCAL-Q-3001', 'onix_lt_2017',
               'Serve no Onix LT 2017? É Monroe original?',
               'answered', now() - interval '6 days', now() - interval '6 days')
            ON CONFLICT (ml_question_id) DO NOTHING;
            INSERT INTO ad_question_answers (question_id, answer_text,
                answered_by, source, created_at)
            SELECT id,
                   'Olá! Serve sim no Onix LT 2017, é Monroe original com garantia de fábrica. Qualquer dúvida estamos à disposição!',
                   'otavio', 'ai_suggestion', now() - interval '6 days'
            FROM ad_questions WHERE ml_question_id = 'LOCAL-Q-3001'
              AND NOT EXISTS (SELECT 1 FROM ad_question_answers a
                              WHERE a.question_id = ad_questions.id);
        END IF;
    END IF;
END;
$$;

CREATE OR REPLACE FUNCTION sp_questions_counts_by_ad(p_company text)
RETURNS TABLE (ad_id integer, total bigint)
LANGUAGE sql STABLE AS $$
    SELECT ad_id, count(*) FROM ad_questions
    WHERE company_id = p_company GROUP BY ad_id
$$;

-- ── Integração real: conexão da loja, webhooks, importação ────────────────
-- O refresh token chega aqui JÁ criptografado (AES-GCM no backend);
-- o banco nunca vê token em claro e o front nunca vê token nenhum.

CREATE OR REPLACE FUNCTION sp_ml_connection_get(p_company text)
RETURNS TABLE (
    id integer, company_id text, ml_user_id bigint, nickname text,
    scopes text, status text, refresh_token_encrypted text,
    connected_by text, connected_at timestamptz,
    last_sync_at timestamptz, last_error text, updated_at timestamptz)
LANGUAGE sql STABLE AS $$
    SELECT id, company_id, ml_user_id, nickname, scopes, status,
           refresh_token_encrypted, connected_by, connected_at,
           last_sync_at, last_error, updated_at
    FROM ml_connections WHERE company_id = p_company;
$$;

CREATE OR REPLACE FUNCTION sp_ml_connection_get_by_ml_user(p_ml_user_id bigint)
RETURNS TABLE (
    id integer, company_id text, ml_user_id bigint, nickname text,
    scopes text, status text, refresh_token_encrypted text,
    connected_by text, connected_at timestamptz,
    last_sync_at timestamptz, last_error text, updated_at timestamptz)
LANGUAGE sql STABLE AS $$
    SELECT id, company_id, ml_user_id, nickname, scopes, status,
           refresh_token_encrypted, connected_by, connected_at,
           last_sync_at, last_error, updated_at
    FROM ml_connections WHERE ml_user_id = p_ml_user_id;
$$;

CREATE OR REPLACE FUNCTION sp_ml_connections_list_connected()
RETURNS TABLE (
    id integer, company_id text, ml_user_id bigint, nickname text,
    scopes text, status text, refresh_token_encrypted text,
    connected_by text, connected_at timestamptz,
    last_sync_at timestamptz, last_error text, updated_at timestamptz)
LANGUAGE sql STABLE AS $$
    SELECT id, company_id, ml_user_id, nickname, scopes, status,
           refresh_token_encrypted, connected_by, connected_at,
           last_sync_at, last_error, updated_at
    FROM ml_connections WHERE status = 'connected' ORDER BY company_id;
$$;

-- Grava (ou substitui) a conexão da company. Se o mesmo ml_user_id já
-- estiver ligado a OUTRA company, o índice único barra — um vendedor,
-- uma loja no FarolML; o backend traduz o erro para mensagem clara.
CREATE OR REPLACE PROCEDURE sp_ml_connection_upsert(
    p_company text, p_ml_user_id bigint, p_nickname text, p_scopes text,
    p_refresh_token_encrypted text, p_connected_by text, p_now timestamptz)
LANGUAGE plpgsql AS $$
BEGIN
    INSERT INTO ml_connections (
        company_id, ml_user_id, nickname, scopes, status,
        refresh_token_encrypted, connected_by, connected_at,
        last_sync_at, last_error, updated_at)
    VALUES (p_company, p_ml_user_id, p_nickname, p_scopes, 'connected',
            p_refresh_token_encrypted, p_connected_by, p_now,
            NULL, '', p_now)
    ON CONFLICT (company_id) DO UPDATE SET
        ml_user_id = EXCLUDED.ml_user_id,
        nickname = EXCLUDED.nickname,
        scopes = EXCLUDED.scopes,
        status = 'connected',
        refresh_token_encrypted = EXCLUDED.refresh_token_encrypted,
        connected_by = EXCLUDED.connected_by,
        connected_at = EXCLUDED.connected_at,
        last_error = '',
        updated_at = EXCLUDED.updated_at;
END;
$$;

-- Renovação do refresh token (o ML gira o refresh a cada uso: gravar o
-- novo é obrigatório, senão a próxima renovação morre com invalid_grant).
CREATE OR REPLACE PROCEDURE sp_ml_connection_update_refresh(
    p_company text, p_refresh_token_encrypted text, p_now timestamptz)
LANGUAGE sql AS $$
    UPDATE ml_connections
    SET refresh_token_encrypted = p_refresh_token_encrypted,
        updated_at = p_now
    WHERE company_id = p_company;
$$;

CREATE OR REPLACE PROCEDURE sp_ml_connection_set_status(
    p_company text, p_status text, p_last_error text, p_now timestamptz)
LANGUAGE sql AS $$
    UPDATE ml_connections
    SET status = p_status, last_error = p_last_error, updated_at = p_now
    WHERE company_id = p_company;
$$;

CREATE OR REPLACE PROCEDURE sp_ml_connection_touch_sync(
    p_company text, p_now timestamptz)
LANGUAGE sql AS $$
    UPDATE ml_connections
    SET last_sync_at = p_now, last_error = '', updated_at = p_now
    WHERE company_id = p_company;
$$;

-- Desconectar apaga a linha inteira: token nenhum fica para trás.
CREATE OR REPLACE PROCEDURE sp_ml_connection_delete(p_company text)
LANGUAGE sql AS $$
    DELETE FROM ml_connections WHERE company_id = p_company;
$$;

-- Webhook: grava deduplicando pelo id do evento. Retorna true se é novo
-- (o receiver responde 200 nos dois casos; duplicado não reprocessa).
CREATE OR REPLACE FUNCTION sp_ml_webhook_event_insert(
    p_event_id text, p_topic text, p_resource text,
    p_ml_user_id bigint, p_payload text, p_now timestamptz)
RETURNS boolean
LANGUAGE plpgsql AS $$
DECLARE
    v_inserted integer;
BEGIN
    INSERT INTO ml_webhook_events (
        event_id, topic, resource, ml_user_id, company_id, payload,
        status, attempts, last_error, received_at, next_attempt_at,
        processed_at)
    VALUES (p_event_id, p_topic, p_resource, p_ml_user_id, '', p_payload,
            'pending', 0, '', p_now, p_now, NULL)
    ON CONFLICT (event_id) DO NOTHING;
    GET DIAGNOSTICS v_inserted = ROW_COUNT;
    RETURN v_inserted > 0;
END;
$$;

-- Reivindica até p_limit eventos vencidos, marcando 'processing' para
-- duas instâncias não pegarem o mesmo evento (FOR UPDATE SKIP LOCKED).
CREATE OR REPLACE FUNCTION sp_ml_webhook_events_claim(
    p_limit integer, p_now timestamptz)
RETURNS TABLE (
    id bigint, event_id text, topic text, resource text,
    ml_user_id bigint, company_id text, payload text, status text,
    attempts integer, last_error text, received_at timestamptz,
    next_attempt_at timestamptz, processed_at timestamptz)
LANGUAGE plpgsql AS $$
BEGIN
    RETURN QUERY
    UPDATE ml_webhook_events e
    SET status = 'processing'
    WHERE e.id IN (
        SELECT w.id FROM ml_webhook_events w
        WHERE w.status = 'pending' AND w.next_attempt_at <= p_now
        ORDER BY w.received_at, w.id
        LIMIT p_limit
        FOR UPDATE SKIP LOCKED)
    RETURNING e.id, e.event_id, e.topic, e.resource, e.ml_user_id,
              e.company_id, e.payload, e.status, e.attempts,
              e.last_error, e.received_at, e.next_attempt_at,
              e.processed_at;
END;
$$;

CREATE OR REPLACE PROCEDURE sp_ml_webhook_event_complete(
    p_id bigint, p_company text, p_now timestamptz)
LANGUAGE sql AS $$
    UPDATE ml_webhook_events
    SET status = 'done', company_id = p_company, processed_at = p_now,
        last_error = ''
    WHERE id = p_id;
$$;

-- Falha: volta para 'pending' com backoff, ou 'dead' (dead-letter)
-- quando as tentativas estouram — uma loja quebrada não trava as outras.
CREATE OR REPLACE PROCEDURE sp_ml_webhook_event_fail(
    p_id bigint, p_error text, p_next_attempt_at timestamptz,
    p_dead boolean)
LANGUAGE sql AS $$
    UPDATE ml_webhook_events
    SET status = CASE WHEN p_dead THEN 'dead' ELSE 'pending' END,
        attempts = attempts + 1,
        last_error = p_error,
        next_attempt_at = p_next_attempt_at
    WHERE id = p_id;
$$;

CREATE OR REPLACE PROCEDURE sp_ml_import_job_create(
    INOUT p_id integer, p_company text, p_now timestamptz)
LANGUAGE plpgsql AS $$
BEGIN
    INSERT INTO ml_import_jobs (
        company_id, status, total_items, imported_items, message,
        started_at, finished_at)
    VALUES (p_company, 'running', 0, 0, '', p_now, NULL)
    RETURNING id INTO p_id;
END;
$$;

CREATE OR REPLACE PROCEDURE sp_ml_import_job_update(
    p_id integer, p_status text, p_total integer, p_imported integer,
    p_message text, p_finished_at timestamptz)
LANGUAGE sql AS $$
    UPDATE ml_import_jobs
    SET status = p_status, total_items = p_total,
        imported_items = p_imported, message = p_message,
        finished_at = p_finished_at
    WHERE id = p_id;
$$;

CREATE OR REPLACE FUNCTION sp_ml_import_job_latest(p_company text)
RETURNS TABLE (
    id integer, company_id text, status text, total_items integer,
    imported_items integer, message text, started_at timestamptz,
    finished_at timestamptz)
LANGUAGE sql STABLE AS $$
    SELECT id, company_id, status, total_items, imported_items,
           message, started_at, finished_at
    FROM ml_import_jobs WHERE company_id = p_company
    ORDER BY started_at DESC, id DESC LIMIT 1;
$$;

-- Upsert do anúncio importado/sincronizado do ML, idempotente por
-- (company_id, ml_id). Não apaga campos locais (foto do painel, notas,
-- identidade visual): atualiza só o que o ML é dono — título, preço,
-- estoque, condição, catálogo e estágio. Retorna o id local do anúncio.
CREATE OR REPLACE FUNCTION sp_ml_ad_upsert(
    p_company text, p_ml_id text, p_title text, p_price numeric,
    p_stock integer, p_sku text, p_condition text,
    p_catalog_product_id text, p_catalog_listing boolean,
    p_stage text, p_published_at timestamptz, p_now timestamptz)
RETURNS integer
LANGUAGE plpgsql AS $$
DECLARE
    v_id integer;
BEGIN
    -- Serializa upserts do mesmo anúncio (importação + webhook ao
    -- mesmo tempo não duplicam). Sem índice único em ads.ml_id:
    -- volumes antigos têm ml_id repetido do seed demo.
    PERFORM pg_advisory_xact_lock(
        hashtext(p_company || '|' || p_ml_id));
    SELECT id INTO v_id FROM ads
    WHERE company_id = p_company AND ml_id = p_ml_id
    ORDER BY id LIMIT 1;
    IF v_id IS NOT NULL THEN
        UPDATE ads SET
            title = p_title,
            price = p_price,
            stock = p_stock,
            sku = COALESCE(NULLIF(p_sku, ''), sku),
            stage = p_stage,
            condition = p_condition,
            catalog_product_id = NULLIF(p_catalog_product_id, ''),
            catalog_listing = p_catalog_listing,
            published_at = COALESCE(published_at, p_published_at),
            ml_sync_status = 'sincronizado',
            ml_sync_message = 'Sincronizado com o Mercado Livre.',
            updated_at = p_now
        WHERE id = v_id;
        RETURN v_id;
    END IF;
    INSERT INTO ads (
        company_id, title, photo_key, price, stock, sku, barcode,
        part_number, oem_code, ml_id, stage, notes, ml_sync_status,
        ml_sync_message, condition, catalog_product_id, catalog_listing,
        published_at, created_at, updated_at)
    VALUES (
        p_company, p_title, NULL, p_price, p_stock, p_sku, NULL, NULL,
        NULL, p_ml_id, p_stage, NULL, 'sincronizado',
        'Importado do Mercado Livre.', p_condition,
        NULLIF(p_catalog_product_id, ''), p_catalog_listing,
        p_published_at, p_now, p_now)
    RETURNING id INTO v_id;
    RETURN v_id;
END;
$$;

CREATE OR REPLACE FUNCTION sp_ml_ad_id_by_ml_id(
    p_company text, p_ml_id text)
RETURNS integer
LANGUAGE sql STABLE AS $$
    SELECT COALESCE((
        SELECT id FROM ads
        WHERE company_id = p_company AND ml_id = p_ml_id
        ORDER BY id LIMIT 1), 0);
$$;


-- ── Cadastro público e planos (2026-12-17) ─────────────────────────────────
-- O cadastro público cria a company e o usuário principal; a
-- verificação de pagamento (hoje sempre "pago", ver
-- IPaymentVerificationService) acontece ANTES, no serviço — aqui só
-- grava. sp_signup_email_taken é a trava de e-mail único entre lojas:
-- username é global e o cadastro usa o próprio e-mail como username.

CREATE OR REPLACE FUNCTION sp_signup_email_taken(p_email text)
RETURNS boolean
LANGUAGE sql STABLE AS $$
    SELECT EXISTS (SELECT 1 FROM credentials
                   WHERE lower(username) = lower(p_email))
        OR EXISTS (SELECT 1 FROM user_permissions
                   WHERE lower(COALESCE(email, '')) = lower(p_email))
        OR EXISTS (SELECT 1 FROM companies
                   WHERE lower(COALESCE(super_user_email, '')) = lower(p_email));
$$;

CREATE OR REPLACE PROCEDURE sp_company_create(
    p_id text, p_name text, p_tagline text,
    p_super_user_username text, p_super_user_email text,
    p_plan text, p_updated_at timestamptz)
LANGUAGE sql AS $$
    INSERT INTO companies (
        id, name, tagline, theme, logo, custom_logo_key,
        super_user_username, super_user_email, super_user_disabled,
        active, inactive_reason, photos_per_ad_limit, max_photos_limit,
        ai_confidence_index, updated_at, plan)
    VALUES (
        p_id, p_name, p_tagline, 'preto', 'sem-logo', NULL,
        p_super_user_username, p_super_user_email, false,
        true, NULL, 50, 50, 0.65, p_updated_at,
        COALESCE(NULLIF(p_plan, ''), 'basic'));
$$;

-- Troca de plano pelo admin da plataforma. As liberações do super
-- usuário são reaplicadas pelo serviço (conjunto do plano) e a
-- cascata derruba o que os demais usuários tinham acima do plano.
CREATE OR REPLACE PROCEDURE sp_company_set_plan(
    p_id text, p_plan text, p_updated_at timestamptz)
LANGUAGE sql AS $$
    UPDATE companies SET plan = p_plan, updated_at = p_updated_at
    WHERE id = p_id;
$$;

-- Forma de conexão do próprio usuário (Configurações): google ou
-- e-mail e senha, e o duplo fator escolhido (none | totp | passkey).
CREATE OR REPLACE PROCEDURE sp_user_connection_save(
    p_company text, p_username text,
    p_connection_method text, p_second_factor text,
    p_updated_at timestamptz)
LANGUAGE sql AS $$
    UPDATE user_permissions SET
        connection_method = p_connection_method,
        second_factor = p_second_factor,
        updated_at = p_updated_at
    WHERE company_id = p_company AND username = p_username;
$$;
