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

CREATE OR REPLACE FUNCTION sp_ad_get(p_id uuid)
RETURNS TABLE (
    id uuid, company_id uuid, title text, photo_key uuid,
    price numeric, stock integer, sku text, barcode text,
    part_number text, oem_code text, ml_id text, stage text,
    notes text, template_version integer, template_active boolean,
    template_republished_at timestamptz, market_price numeric,
    ml_sync_status text, ml_sync_message text,
    created_at timestamptz, updated_at timestamptz,
    condition text, catalog_product_id text, catalog_listing boolean,
    visits integer, sales_count integer, published_at timestamptz)
LANGUAGE sql STABLE AS $$
    SELECT id, company_id, title, photo_key, price, stock,
           COALESCE(sku, ''), COALESCE(barcode, ''), COALESCE(part_number, ''),
           COALESCE(oem_code, ''), COALESCE(ml_id, ''), stage, COALESCE(notes, ''),
           template_version, template_active, template_republished_at,
           market_price, COALESCE(ml_sync_status, ''), COALESCE(ml_sync_message, ''),
           created_at, updated_at,
           condition, COALESCE(catalog_product_id, ''), catalog_listing,
           visits, sales_count, published_at
    FROM ads WHERE id = p_id;
$$;

CREATE OR REPLACE FUNCTION sp_ads_list(
    p_company uuid, p_stage text, p_search text, p_sort text,
    p_offset integer, p_limit integer)
RETURNS TABLE (
    id uuid, company_id uuid, title text, photo_key uuid,
    price numeric, stock integer, sku text, barcode text,
    part_number text, oem_code text, ml_id text, stage text,
    notes text, template_version integer, template_active boolean,
    template_republished_at timestamptz, market_price numeric,
    ml_sync_status text, ml_sync_message text,
    created_at timestamptz, updated_at timestamptz,
    template_outdated boolean)
LANGUAGE sql STABLE AS $$
    SELECT a.id, a.company_id, a.title, a.photo_key, a.price,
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
    WHERE c.id = '01a28b99-2801-7001-8000-000000000001'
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

CREATE OR REPLACE FUNCTION sp_ads_counts(
    p_company uuid, p_stage text, p_search text)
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

CREATE OR REPLACE FUNCTION sp_ads_report(
    p_company uuid, p_report text, p_sort text,
    p_offset integer, p_limit integer)
RETURNS TABLE (
    id uuid, company_id uuid, title text, photo_key uuid,
    price numeric, stock integer, sku text, barcode text,
    part_number text, oem_code text, ml_id text, stage text,
    notes text, template_version integer, template_active boolean,
    template_republished_at timestamptz, market_price numeric,
    ml_sync_status text, ml_sync_message text,
    created_at timestamptz, updated_at timestamptz,
    template_outdated boolean)
LANGUAGE sql STABLE AS $$
    SELECT a.id, a.company_id, a.title, a.photo_key, a.price,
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
    WHERE c.id = '01a28b99-2801-7001-8000-000000000001'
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
    p_company uuid, p_report text)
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

CREATE OR REPLACE FUNCTION sp_ads_republish_queue(
    p_company uuid, p_sort text, p_offset integer, p_limit integer)
RETURNS TABLE (
    id uuid, company_id uuid, title text, photo_key uuid,
    price numeric, stock integer, sku text, barcode text,
    part_number text, oem_code text, ml_id text, stage text,
    notes text, template_version integer, template_active boolean,
    template_republished_at timestamptz, market_price numeric,
    ml_sync_status text, ml_sync_message text,
    created_at timestamptz, updated_at timestamptz,
    template_outdated boolean)
LANGUAGE sql STABLE AS $$
    SELECT a.id, a.company_id, a.title, a.photo_key, a.price,
           a.stock, COALESCE(a.sku, ''), COALESCE(a.barcode, ''),
           COALESCE(a.part_number, ''), COALESCE(a.oem_code, ''),
           COALESCE(a.ml_id, ''), a.stage, COALESCE(a.notes, ''),
           a.template_version, a.template_active, a.template_republished_at,
           a.market_price, COALESCE(a.ml_sync_status, ''),
           COALESCE(a.ml_sync_message, ''), a.created_at, a.updated_at,
           true AS template_outdated
    FROM ads a
    CROSS JOIN settings c
    WHERE c.id = '01a28b99-2801-7001-8000-000000000001'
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

CREATE OR REPLACE FUNCTION sp_ads_republish_queue_total(p_company uuid)
RETURNS bigint
LANGUAGE sql STABLE AS $$
    SELECT COUNT(*) FROM ads a
    CROSS JOIN settings c
    WHERE c.id = '01a28b99-2801-7001-8000-000000000001'
      AND a.company_id = p_company
      AND a.stage IN ('publicado', 'pausado')
      AND (COALESCE(a.template_version, 1) <> c.template_version
           OR COALESCE(a.template_active, true) <> c.template_active);
$$;

CREATE OR REPLACE FUNCTION sp_ads_count_republish(p_company uuid)
RETURNS bigint
LANGUAGE sql STABLE AS $$
    SELECT sp_ads_republish_queue_total(p_company);
$$;

CREATE OR REPLACE FUNCTION sp_ads_republish_batch(
    p_company uuid, p_ids uuid[], p_version integer, p_active boolean,
    p_now timestamptz)
RETURNS TABLE (id uuid, republished boolean, message text)
LANGUAGE plpgsql AS $$
DECLARE
    v_id uuid;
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

CREATE OR REPLACE FUNCTION sp_prices_analysis(p_company uuid)
RETURNS TABLE (
    id uuid, title text, photo_key uuid, ml_id text, stage text,
    price numeric, market_price numeric,
    ml_sync_status text, ml_sync_message text, updated_at timestamptz,
    condition text, catalog_product_id text, catalog_listing boolean,
    visits integer, sales_count integer, published_at timestamptz,
    created_at timestamptz)
LANGUAGE sql STABLE AS $$
    SELECT id, title, photo_key, COALESCE(ml_id, ''), stage,
           price, market_price, COALESCE(ml_sync_status, ''),
           COALESCE(ml_sync_message, ''), updated_at,
           condition, COALESCE(catalog_product_id, ''), catalog_listing,
           visits, sales_count, published_at, created_at
    FROM ads
    WHERE company_id = p_company AND price IS NOT NULL
    ORDER BY updated_at DESC, id DESC;
$$;

CREATE OR REPLACE FUNCTION sp_companies_list()
RETURNS TABLE (
    id uuid, slug text, name text, tagline text, theme text, logo text,
    custom_logo_key uuid, super_user_username text,
    super_user_email text, super_user_disabled boolean,
    active boolean, inactive_reason text,
    photos_per_ad_limit integer, max_photos_limit integer,
    ai_confidence_index double precision, updated_at timestamptz,
    members text[],
    ml_requests_per_second_override double precision,
    ml_max_concurrent_override integer, plan text)
LANGUAGE sql STABLE AS $$
    SELECT l.id, l.slug, l.name, l.tagline, l.theme, l.logo,
           l.custom_logo_key, l.super_user_username,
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

DROP FUNCTION IF EXISTS sp_company_get(uuid);
CREATE OR REPLACE FUNCTION sp_company_get(p_id uuid)
RETURNS TABLE (
    id uuid, slug text, name text, tagline text, theme text, logo text,
    custom_logo_key uuid, super_user_username text,
    super_user_email text, super_user_disabled boolean,
    active boolean, inactive_reason text,
    photos_per_ad_limit integer, max_photos_limit integer,
    ai_confidence_index double precision, updated_at timestamptz,
    ml_requests_per_second_override double precision,
    ml_max_concurrent_override integer, plan text,
    initial_registration_field text, appearance text,
    template_active boolean, template_html text,
    template_version integer, sale_fee_percent numeric,
    items_per_page integer, items_per_page_prices integer,
    items_per_page_reports integer, items_per_page_republish integer,
    items_per_page_catalog integer)
LANGUAGE sql STABLE AS $$
    SELECT id, slug, name, tagline, theme, logo, custom_logo_key,
           super_user_username, COALESCE(super_user_email, ''),
           super_user_disabled, active, COALESCE(inactive_reason, ''),
           photos_per_ad_limit, max_photos_limit, ai_confidence_index,
           updated_at, ml_requests_per_second_override,
           ml_max_concurrent_override, plan,
           initial_registration_field, appearance, template_active,
           COALESCE(template_html, ''), template_version,
           sale_fee_percent, items_per_page, items_per_page_prices,
           items_per_page_reports, items_per_page_republish,
           items_per_page_catalog
    FROM companies WHERE id = p_id;
$$;

CREATE OR REPLACE FUNCTION sp_users_list(p_company uuid)
RETURNS TABLE (
    id uuid, company_id uuid, username text, email text,
    can_create_ads boolean, can_publish_ads boolean,
    can_change_price boolean, can_edit_identity boolean,
    can_edit_banner boolean, can_edit_margin boolean,
    can_edit_photo_limit boolean, can_edit_ai_index boolean,
    can_validate_price boolean, can_view_reports boolean,
    updated_at timestamptz, can_answer_questions boolean,
    can_use_answer_suggestion boolean,
    can_connect_mercado_livre boolean,
    can_use_barcode_lookup boolean, can_use_catalog_dispute boolean,
    can_use_ai_photo boolean, connection_method text,
    second_factor text)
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
RETURNS TABLE (
    id uuid, username text, company_id uuid, role text,
    password_hash text, updated_at timestamptz)
LANGUAGE sql STABLE AS $$
    SELECT id, username, company_id, role, password_hash,
           updated_at
    FROM credentials WHERE username = p_username;
$$;

CREATE OR REPLACE FUNCTION sp_credential_requests_list()
RETURNS TABLE (
    id uuid, company_id uuid, username text, type text,
    new_username text, status text, created_at timestamptz)
LANGUAGE sql STABLE AS $$
    SELECT id, company_id, username, type, COALESCE(new_username, ''),
           status, created_at
    FROM credential_requests ORDER BY created_at DESC;
$$;

CREATE OR REPLACE FUNCTION sp_settings_get()
RETURNS TABLE (
    id uuid, initial_registration_field text, appearance text,
    template_active boolean, template_html text,
    template_version integer, sale_fee_percent numeric,
    items_per_page integer, items_per_page_prices integer,
    items_per_page_reports integer, items_per_page_republish integer,
    updated_at timestamptz, items_per_page_catalog integer,
    ml_requests_per_second_per_company double precision,
    ml_max_concurrent_per_company integer,
    ml_max_concurrent_requests integer, identity_version integer)
LANGUAGE sql STABLE AS $$
    SELECT id, initial_registration_field, appearance, template_active,
           COALESCE(template_html, ''), template_version, sale_fee_percent,
           items_per_page, items_per_page_prices, items_per_page_reports,
           items_per_page_republish, updated_at, items_per_page_catalog,
           ml_requests_per_second_per_company,
           ml_max_concurrent_per_company, ml_max_concurrent_requests,
           identity_version
    FROM settings WHERE id = '01a28b99-2801-7001-8000-000000000001';
$$;

CREATE OR REPLACE FUNCTION sp_catalog_search(p_mode text, p_code text)
RETURNS TABLE (
    id uuid, sku text, barcode text, title text, vehicle text,
    years text, side text, condition text, part_number text,
    oem text, price numeric, stock integer, photo_key uuid)
LANGUAGE sql STABLE AS $$
    SELECT id, sku, barcode, title, vehicle, years, side, condition,
           part_number, oem, price, stock, photo_key
    FROM catalog_lookup
    WHERE (p_mode = 'sku' AND sku = p_code)
       OR (p_mode = 'foto' AND photo_key::text = p_code)
       OR (p_mode <> 'sku' AND p_mode <> 'foto' AND barcode = p_code)
    LIMIT 1;
$$;

DROP FUNCTION IF EXISTS sp_file_get(uuid);
CREATE OR REPLACE FUNCTION sp_file_get(p_key uuid)
RETURNS TABLE (
    key uuid, mime_type text, content_base64 text,
    external_url text, updated_at timestamptz)
LANGUAGE sql STABLE AS $$
    SELECT key, mime_type, content_base64,
           COALESCE(external_url, ''), updated_at
    FROM files WHERE key = p_key;
$$;

CREATE OR REPLACE PROCEDURE sp_file_set_external_url(
    p_key uuid, p_external_url text, p_updated_at timestamptz)
LANGUAGE sql AS $$
    UPDATE files
    SET external_url = p_external_url, content_base64 = '',
        updated_at = p_updated_at
    WHERE key = p_key;
$$;

CREATE OR REPLACE FUNCTION sp_mock_companies_count()
RETURNS bigint
LANGUAGE sql STABLE AS $$
    SELECT COUNT(*) FROM companies WHERE is_mock;
$$;

CREATE OR REPLACE PROCEDURE sp_mock_cleanup()
LANGUAGE plpgsql AS $$
BEGIN
    DELETE FROM catalog_lookup;
    DELETE FROM credentials
    WHERE company_id IN (SELECT id FROM companies WHERE is_mock);
    DELETE FROM companies WHERE is_mock;
    DELETE FROM files
    WHERE key NOT IN (
        SELECT custom_logo_key FROM companies
        WHERE custom_logo_key IS NOT NULL
        UNION SELECT photo_key FROM ads WHERE photo_key IS NOT NULL
        UNION SELECT photo_key FROM catalog_lookup
        WHERE photo_key IS NOT NULL);
END;
$$;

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

CREATE OR REPLACE PROCEDURE sp_ad_create(
    INOUT p_id uuid,
    p_company uuid, p_title text, p_photo_key uuid, p_price numeric,
    p_stock integer, p_sku text, p_barcode text,
    p_part_number text, p_oem_code text, p_ml_id text,
    p_stage text, p_notes text,
    p_created_at timestamptz, p_updated_at timestamptz,
    p_condition text, p_catalog_product_id text,
    p_catalog_listing boolean)
LANGUAGE plpgsql AS $$
BEGIN
    INSERT INTO ads (
        id, company_id, title, photo_key, price, stock, sku, barcode,
        part_number, oem_code, ml_id, stage, notes,
        created_at, updated_at,
        condition, catalog_product_id, catalog_listing, published_at)
    VALUES (
        COALESCE(NULLIF(p_id, '00000000-0000-0000-0000-000000000000'::uuid),
                 fn_uuid_v7()),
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

CREATE OR REPLACE PROCEDURE sp_ad_update(
    p_id uuid,
    p_company uuid, p_title text, p_photo_key uuid, p_price numeric,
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
        title = p_title, photo_key = p_photo_key,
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
    WHERE id = p_id AND company_id = p_company;
END;
$$;

CREATE OR REPLACE PROCEDURE sp_ad_delete(p_id uuid, p_company uuid)
LANGUAGE sql AS $$
    DELETE FROM ads WHERE id = p_id AND company_id = p_company;
$$;

CREATE OR REPLACE PROCEDURE sp_ad_set_market_price(
    p_id uuid, p_market_price numeric)
LANGUAGE sql AS $$
    UPDATE ads SET market_price = p_market_price WHERE id = p_id;
$$;

CREATE OR REPLACE PROCEDURE sp_ad_set_price(
    p_id uuid, p_company uuid, p_price numeric,
    p_ml_sync_status text, p_ml_sync_message text,
    p_updated_at timestamptz)
LANGUAGE sql AS $$
    UPDATE ads SET
        price = p_price,
        ml_sync_status = p_ml_sync_status,
        ml_sync_message = p_ml_sync_message,
        updated_at = p_updated_at
    WHERE id = p_id AND company_id = p_company;
$$;

CREATE OR REPLACE PROCEDURE sp_company_update(
    p_id uuid, p_name text, p_tagline text, p_theme text, p_logo text,
    p_custom_logo_key uuid, p_super_user_username text, p_super_user_email text,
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

CREATE OR REPLACE PROCEDURE sp_company_settings_update(
    p_id uuid, p_initial_field text, p_appearance text,
    p_template_active boolean, p_template_html text,
    p_template_version integer, p_sale_fee_percent numeric,
    p_items_per_page integer, p_items_per_page_prices integer,
    p_items_per_page_reports integer, p_items_per_page_republish integer,
    p_items_per_page_catalog integer, p_photos_per_ad_limit integer,
    p_max_photos_limit integer, p_ai_confidence_index double precision,
    p_ml_requests_per_second_override double precision,
    p_ml_max_concurrent_override integer, p_updated_at timestamptz)
LANGUAGE sql AS $$
    UPDATE companies SET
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
        photos_per_ad_limit = p_photos_per_ad_limit,
        max_photos_limit = p_max_photos_limit,
        ai_confidence_index = p_ai_confidence_index,
        ml_requests_per_second_override =
            p_ml_requests_per_second_override,
        ml_max_concurrent_override = p_ml_max_concurrent_override,
        updated_at = p_updated_at
    WHERE id = p_id;
$$;

CREATE OR REPLACE PROCEDURE sp_company_delete_permissions(p_company uuid)
LANGUAGE sql AS $$
    DELETE FROM user_permissions WHERE company_id = p_company;
$$;

CREATE OR REPLACE PROCEDURE sp_permission_save(
    p_company uuid, p_username text, p_email text,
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
        CASE WHEN p_second_factor = 'totp' THEN 'totp' ELSE 'none' END, p_updated_at)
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

CREATE OR REPLACE PROCEDURE sp_permission_delete(
    p_company uuid, p_username text)
LANGUAGE sql AS $$
    DELETE FROM user_permissions
    WHERE company_id = p_company AND username = p_username;
$$;

CREATE OR REPLACE PROCEDURE sp_permission_cascade_super_user(
    p_company uuid, p_username text)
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

CREATE OR REPLACE PROCEDURE sp_credential_save(
    p_username text, p_company_id uuid, p_role text, p_password_hash text,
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

CREATE OR REPLACE PROCEDURE sp_settings_ensure()
LANGUAGE sql AS $$
    INSERT INTO settings (
        id, initial_registration_field, appearance, template_active,
        template_html, template_version, sale_fee_percent,
        items_per_page, items_per_page_prices,
        items_per_page_reports, items_per_page_republish,
        updated_at, items_per_page_catalog)
    VALUES (
        '01a28b99-2801-7001-8000-000000000001', 'fotos', 'preto', true, NULL, 1, 17,
        10, 10, 10, 10, now(), 5)
    ON CONFLICT (id) DO NOTHING;
$$;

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
    WHERE id = '01a28b99-2801-7001-8000-000000000001';
END;
$$;

CREATE OR REPLACE PROCEDURE sp_credential_request_create(
    INOUT p_id uuid,
    p_company uuid, p_username text, p_type text, p_new_username text,
    p_status text, p_created_at timestamptz)
LANGUAGE plpgsql AS $$
BEGIN
    INSERT INTO credential_requests (
        id, company_id, username, type, new_username, status, created_at)
    VALUES (
        COALESCE(NULLIF(p_id, '00000000-0000-0000-0000-000000000000'::uuid),
                 fn_uuid_v7()),
        p_company, p_username, p_type, p_new_username, p_status, p_created_at)
    RETURNING id INTO p_id;
END;
$$;

CREATE OR REPLACE PROCEDURE sp_credential_request_resolve(
    p_id uuid, p_status text, p_username text)
LANGUAGE sql AS $$
    UPDATE credential_requests
    SET status = p_status, username = p_username
    WHERE id = p_id;
$$;

CREATE OR REPLACE PROCEDURE sp_file_save(
    p_key uuid, p_mime text, p_base64 text, p_updated_at timestamptz)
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

CREATE OR REPLACE FUNCTION sp_ads_for_sync(p_company uuid)
RETURNS TABLE (
    id uuid, company_id uuid, title text, ml_id text, stage text,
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
    p_id uuid, p_visits integer, p_sales_count integer)
LANGUAGE sql AS $$
    UPDATE ads SET visits = p_visits, sales_count = p_sales_count
    WHERE id = p_id;
$$;

DROP PROCEDURE IF EXISTS sp_question_upsert(
    uuid, uuid, text, text, text, text, timestamptz, timestamptz);
CREATE OR REPLACE PROCEDURE sp_question_upsert(
    p_company uuid, p_ad_id uuid, p_ml_question_id text,
    p_buyer text, p_text text, p_status text,
    p_created_at timestamptz, p_updated_at timestamptz,
    p_answer_text text, p_answered_at timestamptz)
LANGUAGE plpgsql AS $$
DECLARE
    v_id uuid;
    v_status text;
BEGIN
    v_status := CASE
        WHEN p_status = 'answered'
             OR COALESCE(p_answer_text, '') <> ''
        THEN 'answered' ELSE p_status END;
    INSERT INTO ad_questions (
        company_id, ad_id, ml_question_id, buyer_username,
        question_text, status, created_at, updated_at)
    VALUES (p_company, p_ad_id, p_ml_question_id, p_buyer,
            p_text, v_status, p_created_at, p_updated_at)
    ON CONFLICT (ml_question_id) DO UPDATE SET
        question_text = EXCLUDED.question_text,
        buyer_username = EXCLUDED.buyer_username,
        status = CASE
            WHEN ad_questions.status = 'answered'
                 AND EXCLUDED.status = 'pending'
            THEN 'answered'
            ELSE EXCLUDED.status
        END,
        answer_sync_status = CASE
            WHEN EXCLUDED.status = 'answered' THEN ''
            ELSE ad_questions.answer_sync_status END,
        answer_sync_message = CASE
            WHEN EXCLUDED.status = 'answered' THEN ''
            ELSE ad_questions.answer_sync_message END,
        updated_at = EXCLUDED.updated_at
    RETURNING id INTO v_id;
    IF v_status = 'answered'
       AND COALESCE(p_answer_text, '') <> ''
       AND NOT EXISTS (
           SELECT 1 FROM ad_question_answers
           WHERE question_id = v_id) THEN
        INSERT INTO ad_question_answers (
            id, question_id, answer_text, answered_by, source,
            created_at)
        VALUES (
            fn_uuid_v7(), v_id, p_answer_text, 'Mercado Livre',
            'mercado_livre',
            COALESCE(p_answered_at, p_updated_at));
    END IF;
END;
$$;

CREATE OR REPLACE FUNCTION sp_questions_list(
    p_company uuid, p_status text, p_offset integer, p_limit integer)
RETURNS TABLE (
    id uuid, company_id uuid, ad_id uuid, ad_title text,
    photo_key uuid, ml_question_id text, buyer_username text,
    question_text text, status text, created_at timestamptz,
    updated_at timestamptz, answer_text text, answered_by text,
    answer_source text, answered_at timestamptz,
    answer_sync_status text, answer_sync_message text)
LANGUAGE sql STABLE AS $$
    SELECT q.id, q.company_id, q.ad_id, a.title, a.photo_key,
           q.ml_question_id, q.buyer_username, q.question_text, q.status,
           q.created_at, q.updated_at,
           COALESCE(ans.answer_text, ''), COALESCE(ans.answered_by, ''),
           COALESCE(ans.source, ''), ans.created_at,
           q.answer_sync_status, q.answer_sync_message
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

CREATE OR REPLACE FUNCTION sp_questions_counts(p_company uuid, p_status text)
RETURNS TABLE (total bigint, pending bigint)
LANGUAGE sql STABLE AS $$
    SELECT
        (SELECT COUNT(*) FROM ad_questions
         WHERE company_id = p_company
           AND (p_status IS NULL OR p_status = '' OR status = p_status)),
        (SELECT COUNT(*) FROM ad_questions
         WHERE company_id = p_company AND status = 'pending');
$$;

CREATE OR REPLACE FUNCTION sp_question_get(p_id uuid)
RETURNS TABLE (
    id uuid, company_id uuid, ad_id uuid, ad_title text,
    photo_key uuid, ml_question_id text, buyer_username text,
    question_text text, status text, created_at timestamptz,
    updated_at timestamptz, answer_text text, answered_by text,
    answer_source text, answered_at timestamptz,
    answer_sync_status text, answer_sync_message text)
LANGUAGE sql STABLE AS $$
    SELECT q.id, q.company_id, q.ad_id, a.title, a.photo_key,
           q.ml_question_id, q.buyer_username, q.question_text, q.status,
           q.created_at, q.updated_at,
           COALESCE(ans.answer_text, ''), COALESCE(ans.answered_by, ''),
           COALESCE(ans.source, ''), ans.created_at,
           q.answer_sync_status, q.answer_sync_message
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

CREATE OR REPLACE FUNCTION sp_questions_history(
    p_company uuid, p_ad_id uuid, p_buyer text)
RETURNS TABLE (
    id uuid, company_id uuid, ad_id uuid, ad_title text,
    photo_key uuid, ml_question_id text, buyer_username text,
    question_text text, status text, created_at timestamptz,
    updated_at timestamptz, answer_text text, answered_by text,
    answer_source text, answered_at timestamptz,
    answer_sync_status text, answer_sync_message text)
LANGUAGE sql STABLE AS $$
    SELECT q.id, q.company_id, q.ad_id, a.title, a.photo_key,
           q.ml_question_id, q.buyer_username, q.question_text, q.status,
           q.created_at, q.updated_at,
           COALESCE(ans.answer_text, ''), COALESCE(ans.answered_by, ''),
           COALESCE(ans.source, ''), ans.created_at,
           q.answer_sync_status, q.answer_sync_message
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

CREATE OR REPLACE FUNCTION sp_questions_count_by_ad(p_ad_id uuid)
RETURNS bigint
LANGUAGE sql STABLE AS $$
    SELECT COUNT(*) FROM ad_questions WHERE ad_id = p_ad_id;
$$;

CREATE OR REPLACE PROCEDURE sp_question_answer_create(
    INOUT p_id uuid,
    p_question_id uuid, p_answer_text text, p_answered_by text,
    p_source text, p_created_at timestamptz)
LANGUAGE plpgsql AS $$
BEGIN
    INSERT INTO ad_question_answers (
        id, question_id, answer_text, answered_by, source, created_at)
    VALUES (
        COALESCE(NULLIF(p_id, '00000000-0000-0000-0000-000000000000'::uuid),
                 fn_uuid_v7()),
        p_question_id, p_answer_text, p_answered_by, p_source,
        p_created_at)
    ON CONFLICT (id) DO NOTHING
    RETURNING id INTO p_id;
    UPDATE ad_questions
    SET status = 'answered', updated_at = p_created_at,
        answer_sync_status = '', answer_sync_message = ''
    WHERE id = p_question_id;
END;
$$;

CREATE OR REPLACE PROCEDURE sp_question_answer_sync_set(
    p_id uuid, p_status text, p_message text, p_now timestamptz)
LANGUAGE sql AS $$
    UPDATE ad_questions
    SET answer_sync_status = p_status,
        answer_sync_message = p_message,
        updated_at = p_now
    WHERE id = p_id AND status <> 'answered';
$$;

CREATE OR REPLACE PROCEDURE sp_competition_reading_create(
    p_company uuid, p_ad_id uuid, p_catalog_product_id text,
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

CREATE OR REPLACE FUNCTION sp_competition_latest(p_company uuid)
RETURNS TABLE (
    id uuid, company_id uuid, ad_id uuid, catalog_product_id text,
    status text, price_to_win numeric, current_price numeric,
    visit_share double precision,
    competitors_sharing_first_place integer, boosts text,
    winner_seller text, winner_price numeric, read_at timestamptz)
LANGUAGE sql STABLE AS $$
    SELECT DISTINCT ON (ad_id)
        id, company_id, ad_id, catalog_product_id, status,
        price_to_win, current_price, visit_share,
        competitors_sharing_first_place, boosts, winner_seller,
        winner_price, read_at
    FROM competition_readings
    WHERE company_id = p_company
    ORDER BY ad_id, read_at DESC, id DESC;
$$;

CREATE OR REPLACE PROCEDURE sp_price_diagnostic_replace(
    p_company uuid, p_ad_id uuid, p_kind text, p_severity text,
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

CREATE OR REPLACE FUNCTION sp_price_diagnostics_list(p_company uuid)
RETURNS TABLE (
    id uuid, company_id uuid, ad_id uuid, kind text, severity text,
    reason text, suggested_price numeric, created_at timestamptz)
LANGUAGE sql STABLE AS $$
    SELECT id, company_id, ad_id, kind, severity, reason,
           suggested_price, created_at
    FROM price_diagnostics
    WHERE company_id = p_company
    ORDER BY ad_id;
$$;

CREATE OR REPLACE FUNCTION sp_user_preference_get(
    p_company uuid, p_username text, p_key text)
RETURNS text
LANGUAGE sql STABLE AS $$
    SELECT COALESCE((
        SELECT preference_value FROM user_preferences
        WHERE company_id = p_company AND username = p_username
          AND preference_key = p_key), '');
$$;

CREATE OR REPLACE PROCEDURE sp_user_preference_set(
    p_company uuid, p_username text, p_key text, p_value text,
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

CREATE OR REPLACE PROCEDURE sp_ml_local_seed_demo()
LANGUAGE plpgsql AS $$
DECLARE
    v_ad uuid;
BEGIN
    INSERT INTO catalog_lookup (sku, barcode, title, vehicle, years,
        side, condition, part_number, oem, price, stock, photo_key)
    SELECT v.sku, v.barcode, v.title, v.vehicle, v.years, v.side,
           v.condition, v.part_number, v.oem, v.price, v.stock, v.photo_key
    FROM (VALUES
        ('AMT-TRS-MNR', '7896006006062',
         'Amortecedor Traseiro Monroe Onix / Prisma 2013 a 2019',
         'Chevrolet Onix / Prisma', '2013 a 2019', 'Não se aplica',
         'Novo', 'MONROE-ONIX-TR', 'Monroe MONROE-ONIX-TR',
         259.9, 7, '01a28b99-2865-7065-8006-000000000065'),
        ('BAT-BSH-60D', '7894004004048',
         'Bateria Bosch S6X 60D 12V 60Ah Livre de Manutenção',
         'Universal', '—', 'Não se aplica',
         'Novo', 'S6X60D', 'Bosch S6X 60D', 549.9, 10, '01a28b99-2867-7067-8006-000000000067'),
        ('PST-FRT-JG4', '7892002002024',
         'Pastilha de Freio Dianteira — jogo com 4 peças',
         'Aplicação universal (conferir na descrição)', '—',
         'Não se aplica', 'Novo', 'N-1234', 'Cobreq N-1234',
         119.9, 30, '01a28b99-286c-706c-8006-00000000006c'),
        ('BMB-UNV-3BAR', '7893003003031',
         'Bomba de Combustível Elétrica Universal 3 Bar',
         'Universal', '—', 'Não se aplica',
         'Novo', '0580454001', 'OEM Bosch 0580454001',
         189.9, 20, '01a28b99-2868-7068-8006-000000000068')
    ) AS v(sku, barcode, title, vehicle, years, side, condition,
           part_number, oem, price, stock, photo_key)
    WHERE NOT EXISTS (
        SELECT 1 FROM catalog_lookup c WHERE c.sku = v.sku);
    UPDATE ads SET condition = 'novo', catalog_listing = true,
        catalog_product_id = 'MLB-CATALOG-MONROE-ONIX',
        visits = 1240, sales_count = 18,
        published_at = now() - interval '40 days'
    WHERE company_id = '01a28b99-2802-7002-8000-000000000002' AND sku = 'AMT-TRS-MNR' AND visits = 0;
    UPDATE ads SET condition = 'novo', catalog_listing = true,
        catalog_product_id = 'MLB-CATALOG-BATERIA-BOSCH-60',
        visits = 980, sales_count = 31,
        published_at = now() - interval '55 days'
    WHERE company_id = '01a28b99-2802-7002-8000-000000000002' AND sku = 'BAT-BSH-60D' AND visits = 0;
    UPDATE ads SET condition = 'novo', catalog_listing = true,
        catalog_product_id = 'MLB-CATALOG-PASTILHA-FREIO',
        visits = 640, sales_count = 22,
        published_at = now() - interval '30 days'
    WHERE company_id = '01a28b99-2802-7002-8000-000000000002' AND sku = 'PST-FRT-JG4' AND visits = 0;
    UPDATE ads SET condition = 'novo', catalog_listing = true,
        catalog_product_id = 'MLB-CATALOG-BOMBA-UNIVERSAL',
        visits = 150, sales_count = 1,
        published_at = now() - interval '18 days'
    WHERE company_id = '01a28b99-2802-7002-8000-000000000002' AND sku = 'BMB-UNV-3BAR' AND visits = 0;
    UPDATE ads SET condition = 'usado', catalog_listing = false,
        visits = 480, sales_count = 0,
        published_at = now() - interval '32 days'
    WHERE company_id = '01a28b99-2802-7002-8000-000000000002' AND sku = 'ALT-130A-SON' AND visits = 0;
    UPDATE ads SET condition = 'usado', catalog_listing = false,
        visits = 690, sales_count = 0,
        published_at = now() - interval '47 days'
    WHERE company_id = '01a28b99-2802-7002-8000-000000000002' AND sku = 'AMT-DNT-CFP' AND visits = 0;
    UPDATE ads SET condition = 'usado', catalog_listing = false,
        visits = 210, sales_count = 0,
        published_at = now() - interval '21 days'
    WHERE company_id = '01a28b99-2802-7002-8000-000000000002' AND sku = 'FAR-MC-LD' AND visits = 0;
    UPDATE ads SET condition = 'novo', catalog_listing = false,
        visits = 95, sales_count = 2,
        published_at = now() - interval '12 days'
    WHERE company_id = '01a28b99-2802-7002-8000-000000000002' AND sku = 'BMB-FLX-BSH' AND visits = 0;

    IF NOT EXISTS (SELECT 1 FROM ad_questions) THEN
        UPDATE user_permissions
        SET can_answer_questions = true, can_use_answer_suggestion = true
        WHERE (company_id = '01a28b99-2802-7002-8000-000000000002' AND username = 'otavio')
           OR (company_id = '01a28b99-2803-7003-8000-000000000003' AND username = 'douglas');

        SELECT id INTO v_ad FROM ads
        WHERE company_id = '01a28b99-2802-7002-8000-000000000002' AND sku = 'ALT-130A-SON' LIMIT 1;
        IF v_ad IS NOT NULL THEN
            INSERT INTO ad_questions (company_id, ad_id, ml_question_id,
                buyer_username, question_text, status, created_at, updated_at)
            VALUES
              ('01a28b99-2802-7002-8000-000000000002', v_ad, 'LOCAL-Q-1001', 'comprador_marcio',
               'Serve no Sonata 2008? O alternador é original ou recondicionado?',
               'pending', now() - interval '2 days', now() - interval '2 days'),
              ('01a28b99-2802-7002-8000-000000000002', v_ad, 'LOCAL-Q-1002', 'oficina_do_ze',
               'Faz desconto se eu buscar na loja? Preciso pra hoje.',
               'pending', now() - interval '1 day', now() - interval '1 day'),
              ('01a28b99-2802-7002-8000-000000000002', v_ad, 'LOCAL-Q-1003', 'comprador_marcio',
               'Tem garantia? Quanto tempo?',
               'pending', now() - interval '5 hours', now() - interval '5 hours')
            ON CONFLICT (ml_question_id) DO NOTHING;
        END IF;

        SELECT id INTO v_ad FROM ads
        WHERE company_id = '01a28b99-2802-7002-8000-000000000002' AND sku = 'AMT-DNT-CFP' LIMIT 1;
        IF v_ad IS NOT NULL THEN
            INSERT INTO ad_questions (company_id, ad_id, ml_question_id,
                buyer_username, question_text, status, created_at, updated_at)
            VALUES
              ('01a28b99-2802-7002-8000-000000000002', v_ad, 'LOCAL-Q-2001', 'gol_g5_2011',
               'É o dianteiro esquerdo ou direito? Vende o par?',
               'pending', now() - interval '3 days', now() - interval '3 days'),
              ('01a28b99-2802-7002-8000-000000000002', v_ad, 'LOCAL-Q-2002', 'gol_g5_2011',
               'O frete pra Campinas fica quanto?',
               'pending', now() - interval '2 days', now() - interval '2 days')
            ON CONFLICT (ml_question_id) DO NOTHING;
        END IF;

        SELECT id INTO v_ad FROM ads
        WHERE company_id = '01a28b99-2802-7002-8000-000000000002' AND sku = 'AMT-TRS-MNR' LIMIT 1;
        IF v_ad IS NOT NULL THEN
            INSERT INTO ad_questions (company_id, ad_id, ml_question_id,
                buyer_username, question_text, status, created_at, updated_at)
            VALUES
              ('01a28b99-2802-7002-8000-000000000002', v_ad, 'LOCAL-Q-3001', 'onix_lt_2017',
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

CREATE OR REPLACE FUNCTION sp_questions_counts_by_ad(p_company uuid)
RETURNS TABLE (ad_id uuid, total bigint)
LANGUAGE sql STABLE AS $$
    SELECT ad_id, count(*) FROM ad_questions
    WHERE company_id = p_company GROUP BY ad_id
$$;

CREATE OR REPLACE FUNCTION sp_ml_connection_get(p_company uuid)
RETURNS TABLE (
    id uuid, company_id uuid, ml_user_id bigint, nickname text,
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
    id uuid, company_id uuid, ml_user_id bigint, nickname text,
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
    id uuid, company_id uuid, ml_user_id bigint, nickname text,
    scopes text, status text, refresh_token_encrypted text,
    connected_by text, connected_at timestamptz,
    last_sync_at timestamptz, last_error text, updated_at timestamptz)
LANGUAGE sql STABLE AS $$
    SELECT id, company_id, ml_user_id, nickname, scopes, status,
           refresh_token_encrypted, connected_by, connected_at,
           last_sync_at, last_error, updated_at
    FROM ml_connections WHERE status = 'connected' ORDER BY company_id;
$$;

CREATE OR REPLACE PROCEDURE sp_ml_connection_upsert(
    p_company uuid, p_ml_user_id bigint, p_nickname text, p_scopes text,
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

CREATE OR REPLACE PROCEDURE sp_ml_connection_update_refresh(
    p_company uuid, p_refresh_token_encrypted text, p_now timestamptz)
LANGUAGE sql AS $$
    UPDATE ml_connections
    SET refresh_token_encrypted = p_refresh_token_encrypted,
        updated_at = p_now
    WHERE company_id = p_company;
$$;

CREATE OR REPLACE PROCEDURE sp_ml_connection_set_status(
    p_company uuid, p_status text, p_last_error text, p_now timestamptz)
LANGUAGE sql AS $$
    UPDATE ml_connections
    SET status = p_status, last_error = p_last_error, updated_at = p_now
    WHERE company_id = p_company;
$$;

CREATE OR REPLACE PROCEDURE sp_ml_connection_touch_sync(
    p_company uuid, p_now timestamptz)
LANGUAGE sql AS $$
    UPDATE ml_connections
    SET last_sync_at = p_now, last_error = '', updated_at = p_now
    WHERE company_id = p_company;
$$;

CREATE OR REPLACE PROCEDURE sp_ml_connection_delete(p_company uuid)
LANGUAGE sql AS $$
    DELETE FROM ml_connections WHERE company_id = p_company;
$$;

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
    VALUES (p_event_id, p_topic, p_resource, p_ml_user_id, NULL, p_payload,
            'pending', 0, '', p_now, p_now, NULL)
    ON CONFLICT (event_id) DO NOTHING;
    GET DIAGNOSTICS v_inserted = ROW_COUNT;
    RETURN v_inserted > 0;
END;
$$;

CREATE OR REPLACE FUNCTION sp_ml_webhook_events_claim(
    p_limit integer, p_now timestamptz)
RETURNS TABLE (
    id uuid, event_id text, topic text, resource text,
    ml_user_id bigint, company_id uuid, payload text, status text,
    attempts integer, last_error text, received_at timestamptz,
    next_attempt_at timestamptz, processed_at timestamptz)
LANGUAGE plpgsql AS $$
BEGIN
    RETURN QUERY
    UPDATE ml_webhook_events e
    SET status = 'processing',
        next_attempt_at = p_now + interval '5 minutes'
    WHERE e.id IN (
        SELECT w.id FROM ml_webhook_events w
        WHERE w.status IN ('pending', 'processing')
          AND w.next_attempt_at <= p_now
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
    p_id uuid, p_company uuid, p_now timestamptz)
LANGUAGE sql AS $$
    UPDATE ml_webhook_events
    SET status = 'done', company_id = p_company, processed_at = p_now,
        next_attempt_at = p_now, last_error = ''
    WHERE id = p_id;
$$;

CREATE OR REPLACE PROCEDURE sp_ml_webhook_event_fail(
    p_id uuid, p_error text, p_next_attempt_at timestamptz,
    p_dead boolean)
LANGUAGE sql AS $$
    UPDATE ml_webhook_events
    SET status = CASE WHEN p_dead THEN 'dead' ELSE 'pending' END,
        attempts = attempts + 1,
        last_error = p_error,
        next_attempt_at = p_next_attempt_at
    WHERE id = p_id;
$$;

CREATE OR REPLACE FUNCTION sp_ml_outbox_command_insert(
    p_id uuid, p_company uuid, p_aggregate_type text,
    p_aggregate_id uuid, p_command_type text,
    p_idempotency_key text, p_payload text, p_now timestamptz)
RETURNS boolean
LANGUAGE plpgsql AS $$
DECLARE
    v_inserted integer;
BEGIN
    INSERT INTO ml_outbox_commands (
        id, company_id, aggregate_type, aggregate_id, command_type,
        idempotency_key, payload, status, attempts, last_error,
        created_at, updated_at, next_attempt_at, processed_at)
    VALUES (
        p_id, p_company, p_aggregate_type, p_aggregate_id,
        p_command_type, p_idempotency_key, p_payload::jsonb,
        'pending', 0, '', p_now, p_now, p_now, NULL)
    ON CONFLICT (idempotency_key) DO NOTHING;
    GET DIAGNOSTICS v_inserted = ROW_COUNT;
    RETURN v_inserted > 0;
END;
$$;

CREATE OR REPLACE FUNCTION sp_ml_outbox_commands_claim(
    p_limit integer, p_now timestamptz)
RETURNS TABLE (
    id uuid, company_id uuid, aggregate_type text,
    aggregate_id uuid, command_type text, idempotency_key text,
    payload text, status text, attempts integer, last_error text,
    created_at timestamptz, updated_at timestamptz,
    next_attempt_at timestamptz, processed_at timestamptz)
LANGUAGE plpgsql AS $$
BEGIN
    RETURN QUERY
    UPDATE ml_outbox_commands c
    SET status = 'processing',
        updated_at = p_now,
        next_attempt_at = p_now + interval '5 minutes'
    WHERE c.id IN (
        SELECT o.id FROM ml_outbox_commands o
        WHERE o.status IN ('pending', 'processing')
          AND o.next_attempt_at <= p_now
        ORDER BY o.created_at, o.id
        LIMIT p_limit
        FOR UPDATE SKIP LOCKED)
    RETURNING c.id, c.company_id, c.aggregate_type, c.aggregate_id,
              c.command_type, c.idempotency_key, c.payload::text,
              c.status, c.attempts, c.last_error, c.created_at,
              c.updated_at, c.next_attempt_at, c.processed_at;
END;
$$;

CREATE OR REPLACE FUNCTION sp_ml_outbox_commands_recent(
    p_limit integer)
RETURNS TABLE (
    id uuid, company_id uuid, aggregate_type text,
    aggregate_id uuid, command_type text, status text,
    attempts integer, last_error text, created_at timestamptz,
    updated_at timestamptz, next_attempt_at timestamptz,
    processed_at timestamptz)
LANGUAGE sql AS $$
    SELECT id, company_id, aggregate_type, aggregate_id,
           command_type, status, attempts, last_error,
           created_at, updated_at, next_attempt_at, processed_at
    FROM ml_outbox_commands
    ORDER BY created_at DESC, id DESC
    LIMIT GREATEST(1, LEAST(p_limit, 100));
$$;

CREATE OR REPLACE PROCEDURE sp_ml_outbox_command_complete(
    p_id uuid, p_now timestamptz)
LANGUAGE sql AS $$
    UPDATE ml_outbox_commands
    SET status = 'done', processed_at = p_now, updated_at = p_now,
        next_attempt_at = p_now, last_error = ''
    WHERE id = p_id;
$$;

CREATE OR REPLACE PROCEDURE sp_ml_outbox_command_fail(
    p_id uuid, p_error text, p_next_attempt_at timestamptz,
    p_dead boolean)
LANGUAGE sql AS $$
    UPDATE ml_outbox_commands
    SET status = CASE WHEN p_dead THEN 'dead' ELSE 'pending' END,
        attempts = attempts + 1,
        last_error = p_error,
        updated_at = now(),
        next_attempt_at = p_next_attempt_at
    WHERE id = p_id;
$$;

CREATE OR REPLACE FUNCTION sp_company_cleanup_by_slug(p_slug text)
RETURNS boolean
LANGUAGE plpgsql AS $$
DECLARE
    v_company uuid;
BEGIN
    SELECT id INTO v_company FROM companies WHERE slug = p_slug;
    IF v_company IS NULL THEN
        RETURN false;
    END IF;
    DELETE FROM credentials WHERE company_id = v_company;
    DELETE FROM companies WHERE id = v_company;
    RETURN true;
END;
$$;

DROP PROCEDURE IF EXISTS sp_ml_import_job_create(uuid, uuid, timestamptz);
CREATE OR REPLACE PROCEDURE sp_ml_import_job_create(
    INOUT p_id uuid, p_company uuid, p_kind text, p_now timestamptz)
LANGUAGE plpgsql AS $$
DECLARE
    v_active uuid;
BEGIN
    SELECT id INTO v_active FROM ml_import_jobs
    WHERE company_id = p_company
      AND status IN ('queued', 'running')
      AND started_at >= p_now - interval '2 hours'
    ORDER BY started_at, id LIMIT 1;
    IF v_active IS NOT NULL THEN
        p_id := v_active;
        RETURN;
    END IF;
    INSERT INTO ml_import_jobs (
        id, company_id, kind, status, total_items, imported_items, message,
        started_at, finished_at)
    VALUES (
        COALESCE(NULLIF(p_id, '00000000-0000-0000-0000-000000000000'::uuid),
                 fn_uuid_v7()),
        p_company, p_kind, 'queued', 0, 0, '', p_now, NULL)
    RETURNING id INTO p_id;
END;
$$;

DROP FUNCTION IF EXISTS sp_ml_import_job_claim_next(timestamptz);
CREATE OR REPLACE FUNCTION sp_ml_import_job_claim_next(p_now timestamptz)
RETURNS TABLE (
    id uuid, company_id uuid, kind text, status text, total_items integer,
    imported_items integer, message text, started_at timestamptz,
    finished_at timestamptz)
LANGUAGE plpgsql AS $$
BEGIN
    RETURN QUERY
    UPDATE ml_import_jobs j
    SET status = 'running', started_at = p_now
    WHERE j.id = (
        SELECT w.id FROM ml_import_jobs w
        WHERE w.status = 'queued'
           OR (w.status = 'running'
               AND w.started_at < p_now - interval '2 hours')
        ORDER BY w.started_at, w.id
        LIMIT 1
        FOR UPDATE SKIP LOCKED)
    RETURNING j.id, j.company_id, j.kind, j.status, j.total_items,
              j.imported_items, j.message, j.started_at, j.finished_at;
END;
$$;

CREATE OR REPLACE PROCEDURE sp_ml_import_job_update(
    p_id uuid, p_status text, p_total integer, p_imported integer,
    p_message text, p_finished_at timestamptz)
LANGUAGE sql AS $$
    UPDATE ml_import_jobs
    SET status = p_status, total_items = p_total,
        imported_items = p_imported, message = p_message,
        finished_at = p_finished_at
    WHERE id = p_id;
$$;

DROP FUNCTION IF EXISTS sp_ml_import_job_latest(uuid);
CREATE OR REPLACE FUNCTION sp_ml_import_job_latest(
    p_company uuid, p_kind text)
RETURNS TABLE (
    id uuid, company_id uuid, kind text, status text, total_items integer,
    imported_items integer, message text, started_at timestamptz,
    finished_at timestamptz)
LANGUAGE sql STABLE AS $$
    SELECT id, company_id, kind, status, total_items, imported_items,
           message, started_at, finished_at
    FROM ml_import_jobs
    WHERE company_id = p_company AND kind = p_kind
    ORDER BY started_at DESC, id DESC LIMIT 1;
$$;

CREATE OR REPLACE FUNCTION sp_ml_ad_upsert(
    p_company uuid, p_ml_id text, p_title text, p_price numeric,
    p_stock integer, p_sku text, p_condition text,
    p_catalog_product_id text, p_catalog_listing boolean,
    p_stage text, p_published_at timestamptz, p_now timestamptz)
RETURNS uuid
LANGUAGE plpgsql AS $$
DECLARE
    v_id uuid;
BEGIN
    PERFORM pg_advisory_xact_lock(
        hashtext(p_company::text || '|' || p_ml_id));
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
    p_company uuid, p_ml_id text)
RETURNS uuid
LANGUAGE sql STABLE AS $$
    SELECT COALESCE((
        SELECT id FROM ads
        WHERE company_id = p_company AND ml_id = p_ml_id
        ORDER BY id LIMIT 1),
        '00000000-0000-0000-0000-000000000000'::uuid);
$$;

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
    p_id uuid, p_slug text, p_name text, p_tagline text,
    p_super_user_username text, p_super_user_email text,
    p_plan text, p_updated_at timestamptz)
LANGUAGE sql AS $$
    INSERT INTO companies (
        id, slug, name, tagline, theme, logo, custom_logo_key,
        super_user_username, super_user_email, super_user_disabled,
        active, inactive_reason, photos_per_ad_limit, max_photos_limit,
        ai_confidence_index, updated_at, plan,
        initial_registration_field, appearance, template_active,
        template_html, template_version, sale_fee_percent,
        items_per_page, items_per_page_prices, items_per_page_reports,
        items_per_page_republish, items_per_page_catalog)
    SELECT
        COALESCE(NULLIF(p_id, '00000000-0000-0000-0000-000000000000'::uuid),
                 fn_uuid_v7()),
        p_slug, p_name, p_tagline, 'preto', 'sem-logo', NULL,
        p_super_user_username, p_super_user_email, false,
        true, NULL, 50, 50, 0.65, p_updated_at,
        COALESCE(NULLIF(p_plan, ''), 'basic'),
           COALESCE(s.initial_registration_field, 'fotos'),
           COALESCE(s.appearance, 'preto'),
           COALESCE(s.template_active, true),
           COALESCE(s.template_html, ''),
           COALESCE(s.template_version, 1),
           COALESCE(s.sale_fee_percent, 17),
           COALESCE(s.items_per_page, 10),
           COALESCE(s.items_per_page_prices, 10),
           COALESCE(s.items_per_page_reports, 10),
           COALESCE(s.items_per_page_republish, 10),
           COALESCE(s.items_per_page_catalog, 5)
    FROM (SELECT 1) AS seed
    LEFT JOIN settings s
      ON s.id = '01a28b99-2801-7001-8000-000000000001';
$$;

CREATE OR REPLACE PROCEDURE sp_company_set_plan(
    p_id uuid, p_plan text, p_updated_at timestamptz)
LANGUAGE sql AS $$
    UPDATE companies SET plan = p_plan, updated_at = p_updated_at
    WHERE id = p_id;
$$;

CREATE OR REPLACE PROCEDURE sp_user_connection_save(
    p_company uuid, p_username text,
    p_connection_method text, p_second_factor text,
    p_updated_at timestamptz)
LANGUAGE sql AS $$
    UPDATE user_permissions SET
        connection_method = p_connection_method,
        second_factor = CASE WHEN p_second_factor = 'totp'
            THEN 'totp' ELSE 'none' END,
        updated_at = p_updated_at
    WHERE company_id = p_company AND username = p_username;
$$;

CREATE OR REPLACE FUNCTION sp_signup_create_company(
    p_company_id uuid, p_slug text, p_company_name text, p_tagline text,
    p_email text, p_plan text,
    p_create_ads boolean, p_publish_ads boolean, p_change_price boolean,
    p_edit_identity boolean, p_edit_banner boolean,
    p_edit_margin boolean, p_edit_photo_limit boolean,
    p_edit_ai_index boolean, p_validate_price boolean,
    p_view_reports boolean, p_answer_questions boolean,
    p_use_answer_suggestion boolean, p_connect_mercado_livre boolean,
    p_use_barcode_lookup boolean, p_use_catalog_dispute boolean,
    p_use_ai_photo boolean, p_connection_method text,
    p_second_factor text, p_password_hash text, p_now timestamptz)
RETURNS boolean
LANGUAGE plpgsql AS $$
BEGIN
    IF sp_signup_email_taken(p_email) THEN
        RETURN false;
    END IF;
    IF EXISTS (SELECT 1 FROM companies WHERE id = p_company_id OR slug = p_slug) THEN
        RETURN false;
    END IF;
    INSERT INTO companies (
        id, slug, name, tagline, theme, logo, custom_logo_key,
        super_user_username, super_user_email, super_user_disabled,
        active, inactive_reason, photos_per_ad_limit, max_photos_limit,
        ai_confidence_index, updated_at, plan,
        initial_registration_field, appearance, template_active,
        template_html, template_version, sale_fee_percent,
        items_per_page, items_per_page_prices, items_per_page_reports,
        items_per_page_republish, items_per_page_catalog)
    SELECT
        p_company_id, p_slug, p_company_name, p_tagline, 'preto', 'sem-logo', NULL,
        p_email, p_email, false, true, NULL, 50, 50, 0.65, p_now,
        COALESCE(NULLIF(p_plan, ''), 'basic'),
           COALESCE(s.initial_registration_field, 'fotos'),
           COALESCE(s.appearance, 'preto'),
           COALESCE(s.template_active, true),
           COALESCE(s.template_html, ''),
           COALESCE(s.template_version, 1),
           COALESCE(s.sale_fee_percent, 17),
           COALESCE(s.items_per_page, 10),
           COALESCE(s.items_per_page_prices, 10),
           COALESCE(s.items_per_page_reports, 10),
           COALESCE(s.items_per_page_republish, 10),
           COALESCE(s.items_per_page_catalog, 5)
    FROM (SELECT 1) AS seed
    LEFT JOIN settings s
      ON s.id = '01a28b99-2801-7001-8000-000000000001';
    INSERT INTO user_permissions (
        company_id, username, email, can_create_ads, can_publish_ads,
        can_change_price, can_edit_identity, can_edit_banner, can_edit_margin,
        can_edit_photo_limit, can_edit_ai_index, can_validate_price,
        can_view_reports, can_answer_questions,
        can_use_answer_suggestion, can_connect_mercado_livre,
        can_use_barcode_lookup, can_use_catalog_dispute,
        can_use_ai_photo, connection_method, second_factor, updated_at)
    VALUES (
        p_company_id, p_email, p_email, p_create_ads, p_publish_ads,
        p_change_price, p_edit_identity, p_edit_banner,
        p_edit_margin, p_edit_photo_limit, p_edit_ai_index,
        p_validate_price, p_view_reports, p_answer_questions,
        p_use_answer_suggestion, p_connect_mercado_livre,
        p_use_barcode_lookup, p_use_catalog_dispute,
        p_use_ai_photo,
        COALESCE(NULLIF(p_connection_method, ''), 'password'),
        CASE WHEN p_second_factor = 'totp' THEN 'totp' ELSE 'none' END, p_now);
    INSERT INTO credentials (
        username, company_id, role, password_hash, updated_at)
    VALUES (p_email, p_company_id, 'comum', p_password_hash, p_now);
    RETURN true;
END;
$$;

CREATE OR REPLACE PROCEDURE sp_manager_access_link_create(
    p_id uuid, p_company uuid, p_username text, p_token_hash text,
    p_created_by text, p_created_at timestamptz, p_expires_at timestamptz)
LANGUAGE plpgsql AS $$
BEGIN
    UPDATE manager_access_links
    SET revoked_at = p_created_at
    WHERE company_id = p_company
      AND lower(username) = lower(p_username)
      AND consumed_at IS NULL
      AND revoked_at IS NULL;
    INSERT INTO manager_access_links (
        id, company_id, username, token_hash, created_by,
        created_at, expires_at)
    VALUES (
        p_id, p_company, p_username, p_token_hash, p_created_by,
        p_created_at, p_expires_at);
END;
$$;

CREATE OR REPLACE FUNCTION sp_manager_access_link_consume(
    p_token_hash text, p_now timestamptz)
RETURNS TABLE (company_id uuid, username text, email text)
LANGUAGE sql AS $$
    UPDATE manager_access_links l
    SET consumed_at = p_now
    FROM companies c
    WHERE l.token_hash = p_token_hash
      AND l.consumed_at IS NULL
      AND l.revoked_at IS NULL
      AND l.expires_at > p_now
      AND c.id = l.company_id
      AND c.active
      AND NOT c.super_user_disabled
      AND lower(c.super_user_username) = lower(l.username)
      AND EXISTS (
          SELECT 1 FROM user_permissions u
          WHERE u.company_id = l.company_id
            AND lower(u.username) = lower(l.username))
    RETURNING l.company_id, l.username,
              COALESCE(c.super_user_email, '');
$$;

CREATE OR REPLACE FUNCTION sp_post_sale_conversation_upsert(
    p_company uuid, p_pack_id text, p_order_id text,
    p_buyer_id bigint, p_buyer_nickname text,
    p_recipient_user_id bigint, p_product_title text,
    p_ml_item_id text, p_order_status text,
    p_shipment_status text, p_shipment_substatus text,
    p_handling_deadline timestamptz, p_now timestamptz)
RETURNS uuid
LANGUAGE plpgsql AS $$
DECLARE
    v_id uuid;
BEGIN
    INSERT INTO post_sale_conversations (
        company_id, pack_id, order_id, buyer_id, buyer_nickname,
        recipient_user_id, product_title, ml_item_id, order_status,
        shipment_status, shipment_substatus, handling_deadline,
        created_at, updated_at)
    VALUES (
        p_company, p_pack_id, COALESCE(p_order_id, ''),
        COALESCE(p_buyer_id, 0), COALESCE(p_buyer_nickname, ''),
        COALESCE(p_recipient_user_id, 0),
        COALESCE(p_product_title, ''), COALESCE(p_ml_item_id, ''),
        COALESCE(p_order_status, ''),
        COALESCE(p_shipment_status, ''),
        COALESCE(p_shipment_substatus, ''), p_handling_deadline,
        p_now, p_now)
    ON CONFLICT (company_id, pack_id) DO UPDATE SET
        order_id = CASE
            WHEN COALESCE(EXCLUDED.order_id, '') <> ''
            THEN EXCLUDED.order_id
            ELSE post_sale_conversations.order_id END,
        buyer_id = CASE
            WHEN EXCLUDED.buyer_id <> 0 THEN EXCLUDED.buyer_id
            ELSE post_sale_conversations.buyer_id END,
        buyer_nickname = CASE
            WHEN EXCLUDED.buyer_nickname <> ''
            THEN EXCLUDED.buyer_nickname
            ELSE post_sale_conversations.buyer_nickname END,
        recipient_user_id = CASE
            WHEN EXCLUDED.recipient_user_id <> 0
            THEN EXCLUDED.recipient_user_id
            ELSE post_sale_conversations.recipient_user_id END,
        product_title = CASE
            WHEN EXCLUDED.product_title <> ''
            THEN EXCLUDED.product_title
            ELSE post_sale_conversations.product_title END,
        ml_item_id = CASE
            WHEN EXCLUDED.ml_item_id <> ''
            THEN EXCLUDED.ml_item_id
            ELSE post_sale_conversations.ml_item_id END,
        order_status = CASE
            WHEN EXCLUDED.order_status <> ''
            THEN EXCLUDED.order_status
            ELSE post_sale_conversations.order_status END,
        shipment_status = CASE
            WHEN EXCLUDED.shipment_status <> ''
            THEN EXCLUDED.shipment_status
            ELSE post_sale_conversations.shipment_status END,
        shipment_substatus = CASE
            WHEN EXCLUDED.shipment_substatus <> ''
            THEN EXCLUDED.shipment_substatus
            ELSE post_sale_conversations.shipment_substatus END,
        handling_deadline = COALESCE(
            EXCLUDED.handling_deadline,
            post_sale_conversations.handling_deadline),
        updated_at = EXCLUDED.updated_at
    RETURNING id INTO v_id;
    RETURN v_id;
END;
$$;

CREATE OR REPLACE FUNCTION sp_post_sale_conversations_list(
    p_company uuid, p_search text, p_filter text,
    p_offset integer, p_limit integer)
RETURNS TABLE (
    id uuid, company_id uuid, pack_id text, order_id text,
    buyer_id bigint, buyer_nickname text, recipient_user_id bigint,
    product_title text, ml_item_id text, order_status text,
    shipment_status text, shipment_substatus text,
    handling_deadline timestamptz, unread_count integer,
    last_message_at timestamptz, last_message_text text,
    last_message_direction text, created_at timestamptz,
    updated_at timestamptz)
LANGUAGE sql STABLE AS $$
    SELECT c.id, c.company_id, c.pack_id, c.order_id, c.buyer_id,
           c.buyer_nickname, c.recipient_user_id, c.product_title,
           c.ml_item_id, c.order_status, c.shipment_status,
           c.shipment_substatus, c.handling_deadline, c.unread_count,
           c.last_message_at, c.last_message_text,
           c.last_message_direction, c.created_at, c.updated_at
    FROM post_sale_conversations c
    WHERE c.company_id = p_company
      AND (COALESCE(p_filter, '') <> 'unread' OR c.unread_count > 0)
      AND (COALESCE(p_search, '') = ''
           OR c.buyer_nickname ILIKE '%' || p_search || '%'
           OR c.order_id ILIKE '%' || p_search || '%'
           OR c.pack_id ILIKE '%' || p_search || '%'
           OR c.product_title ILIKE '%' || p_search || '%')
    ORDER BY (c.unread_count > 0) DESC,
             c.last_message_at DESC NULLS LAST,
             c.updated_at DESC
    OFFSET p_offset LIMIT p_limit;
$$;

CREATE OR REPLACE FUNCTION sp_post_sale_conversations_counts(
    p_company uuid, p_search text, p_filter text)
RETURNS TABLE (total bigint, unread_total bigint)
LANGUAGE sql STABLE AS $$
    SELECT
        (SELECT COUNT(*) FROM post_sale_conversations c
         WHERE c.company_id = p_company
           AND (COALESCE(p_filter, '') <> 'unread'
                OR c.unread_count > 0)
           AND (COALESCE(p_search, '') = ''
                OR c.buyer_nickname ILIKE '%' || p_search || '%'
                OR c.order_id ILIKE '%' || p_search || '%'
                OR c.pack_id ILIKE '%' || p_search || '%'
                OR c.product_title ILIKE '%' || p_search || '%')),
        (SELECT COALESCE(SUM(unread_count), 0)
         FROM post_sale_conversations
         WHERE company_id = p_company);
$$;

CREATE OR REPLACE FUNCTION sp_post_sale_conversation_get(p_id uuid)
RETURNS TABLE (
    id uuid, company_id uuid, pack_id text, order_id text,
    buyer_id bigint, buyer_nickname text, recipient_user_id bigint,
    product_title text, ml_item_id text, order_status text,
    shipment_status text, shipment_substatus text,
    handling_deadline timestamptz, unread_count integer,
    last_message_at timestamptz, last_message_text text,
    last_message_direction text, created_at timestamptz,
    updated_at timestamptz)
LANGUAGE sql STABLE AS $$
    SELECT c.id, c.company_id, c.pack_id, c.order_id, c.buyer_id,
           c.buyer_nickname, c.recipient_user_id, c.product_title,
           c.ml_item_id, c.order_status, c.shipment_status,
           c.shipment_substatus, c.handling_deadline, c.unread_count,
           c.last_message_at, c.last_message_text,
           c.last_message_direction, c.created_at, c.updated_at
    FROM post_sale_conversations c
    WHERE c.id = p_id;
$$;

CREATE OR REPLACE FUNCTION sp_post_sale_conversation_get_by_pack(
    p_company uuid, p_pack_id text)
RETURNS TABLE (
    id uuid, company_id uuid, pack_id text, order_id text,
    buyer_id bigint, buyer_nickname text, recipient_user_id bigint,
    product_title text, ml_item_id text, order_status text,
    shipment_status text, shipment_substatus text,
    handling_deadline timestamptz, unread_count integer,
    last_message_at timestamptz, last_message_text text,
    last_message_direction text, created_at timestamptz,
    updated_at timestamptz)
LANGUAGE sql STABLE AS $$
    SELECT c.id, c.company_id, c.pack_id, c.order_id, c.buyer_id,
           c.buyer_nickname, c.recipient_user_id, c.product_title,
           c.ml_item_id, c.order_status, c.shipment_status,
           c.shipment_substatus, c.handling_deadline, c.unread_count,
           c.last_message_at, c.last_message_text,
           c.last_message_direction, c.created_at, c.updated_at
    FROM post_sale_conversations c
    WHERE c.company_id = p_company AND c.pack_id = p_pack_id;
$$;

CREATE OR REPLACE FUNCTION sp_post_sale_messages_list(
    p_conversation uuid, p_offset integer, p_limit integer)
RETURNS TABLE (
    id uuid, company_id uuid, conversation_id uuid,
    ml_message_id text, direction text, sender_user_id bigint,
    recipient_user_id bigint, message_text text, sync_status text,
    sync_message text, sent_by text, ml_created_at timestamptz,
    created_at timestamptz, updated_at timestamptz)
LANGUAGE sql STABLE AS $$
    SELECT m.id, m.company_id, m.conversation_id, m.ml_message_id,
           m.direction, m.sender_user_id, m.recipient_user_id,
           m.message_text, m.sync_status, m.sync_message, m.sent_by,
           m.ml_created_at, m.created_at, m.updated_at
    FROM (
        SELECT *
        FROM post_sale_messages
        WHERE conversation_id = p_conversation
        ORDER BY COALESCE(ml_created_at, created_at) DESC,
                 created_at DESC, id DESC
        OFFSET p_offset LIMIT p_limit
    ) m
    ORDER BY COALESCE(m.ml_created_at, m.created_at) ASC,
             m.created_at ASC, m.id ASC;
$$;

CREATE OR REPLACE FUNCTION sp_post_sale_message_get(p_id uuid)
RETURNS TABLE (
    id uuid, company_id uuid, conversation_id uuid,
    ml_message_id text, direction text, sender_user_id bigint,
    recipient_user_id bigint, message_text text, sync_status text,
    sync_message text, sent_by text, ml_created_at timestamptz,
    created_at timestamptz, updated_at timestamptz)
LANGUAGE sql STABLE AS $$
    SELECT m.id, m.company_id, m.conversation_id, m.ml_message_id,
           m.direction, m.sender_user_id, m.recipient_user_id,
           m.message_text, m.sync_status, m.sync_message, m.sent_by,
           m.ml_created_at, m.created_at, m.updated_at
    FROM post_sale_messages m
    WHERE m.id = p_id;
$$;

CREATE OR REPLACE PROCEDURE sp_post_sale_message_upsert_ml(
    p_company uuid, p_conversation uuid, p_ml_message_id text,
    p_direction text, p_sender_user_id bigint,
    p_recipient_user_id bigint, p_text text,
    p_ml_created_at timestamptz, p_now timestamptz)
LANGUAGE plpgsql AS $$
DECLARE
    v_local_id uuid;
    v_inserted_id uuid;
BEGIN
    IF COALESCE(p_ml_message_id, '') = '' THEN
        RETURN;
    END IF;
    IF p_direction = 'seller' THEN
        SELECT id INTO v_local_id
        FROM post_sale_messages
        WHERE conversation_id = p_conversation
          AND ml_message_id = ''
          AND message_text = p_text
          AND sync_status IN ('queued', 'sending', 'sent', 'failed')
        ORDER BY created_at ASC, id ASC
        LIMIT 1;
        IF v_local_id IS NOT NULL THEN
            UPDATE post_sale_messages
            SET ml_message_id = p_ml_message_id,
                sender_user_id = p_sender_user_id,
                recipient_user_id = p_recipient_user_id,
                sync_status = 'sent',
                sync_message = '',
                ml_created_at = p_ml_created_at,
                updated_at = p_now
            WHERE id = v_local_id;
        END IF;
    END IF;
    IF v_local_id IS NULL THEN
        INSERT INTO post_sale_messages (
            company_id, conversation_id, ml_message_id, direction,
            sender_user_id, recipient_user_id, message_text,
            sync_status, sync_message, sent_by, ml_created_at,
            created_at, updated_at)
        VALUES (
            p_company, p_conversation, p_ml_message_id, p_direction,
            p_sender_user_id, p_recipient_user_id, p_text,
            CASE WHEN p_direction = 'seller' THEN 'sent' ELSE '' END,
            '', '', p_ml_created_at, p_now, p_now)
        ON CONFLICT (company_id, ml_message_id)
            WHERE ml_message_id <> ''
        DO NOTHING
        RETURNING id INTO v_inserted_id;
        IF v_inserted_id IS NULL THEN
            UPDATE post_sale_messages
            SET direction = p_direction,
                sender_user_id = p_sender_user_id,
                recipient_user_id = p_recipient_user_id,
                message_text = p_text,
                ml_created_at = p_ml_created_at,
                updated_at = p_now
            WHERE company_id = p_company
              AND ml_message_id = p_ml_message_id;
        END IF;
    END IF;
    UPDATE post_sale_conversations
    SET recipient_user_id = CASE
            WHEN p_direction <> 'seller' AND p_sender_user_id <> 0
            THEN p_sender_user_id
            ELSE recipient_user_id END,
        unread_count = CASE
            WHEN v_inserted_id IS NOT NULL
                 AND p_direction <> 'seller'
            THEN unread_count + 1
            ELSE unread_count END,
        last_message_at = CASE
            WHEN last_message_at IS NULL
                 OR p_ml_created_at >= last_message_at
            THEN p_ml_created_at ELSE last_message_at END,
        last_message_text = CASE
            WHEN last_message_at IS NULL
                 OR p_ml_created_at >= last_message_at
            THEN p_text ELSE last_message_text END,
        last_message_direction = CASE
            WHEN last_message_at IS NULL
                 OR p_ml_created_at >= last_message_at
            THEN p_direction ELSE last_message_direction END,
        updated_at = p_now
    WHERE id = p_conversation;
END;
$$;

CREATE OR REPLACE PROCEDURE sp_post_sale_message_create_local(
    p_id uuid, p_company uuid, p_conversation uuid,
    p_recipient_user_id bigint, p_text text, p_sent_by text,
    p_now timestamptz)
LANGUAGE plpgsql AS $$
BEGIN
    INSERT INTO post_sale_messages (
        id, company_id, conversation_id, ml_message_id, direction,
        sender_user_id, recipient_user_id, message_text,
        sync_status, sync_message, sent_by, ml_created_at,
        created_at, updated_at)
    VALUES (
        p_id, p_company, p_conversation, '', 'seller', 0,
        p_recipient_user_id, p_text, 'queued',
        'Mensagem na fila de envio ao Mercado Livre.',
        p_sent_by, NULL, p_now, p_now)
    ON CONFLICT (id) DO NOTHING;
    UPDATE post_sale_conversations
    SET last_message_at = p_now,
        last_message_text = p_text,
        last_message_direction = 'seller',
        updated_at = p_now
    WHERE id = p_conversation;
END;
$$;

CREATE OR REPLACE PROCEDURE sp_post_sale_message_sync_set(
    p_id uuid, p_sync_status text, p_sync_message text,
    p_ml_message_id text, p_ml_created_at timestamptz,
    p_now timestamptz)
LANGUAGE plpgsql AS $$
DECLARE
    v_conversation uuid;
BEGIN
    UPDATE post_sale_messages
    SET sync_status = p_sync_status,
        sync_message = COALESCE(p_sync_message, ''),
        ml_message_id = CASE
            WHEN COALESCE(p_ml_message_id, '') <> ''
            THEN p_ml_message_id ELSE ml_message_id END,
        ml_created_at = COALESCE(p_ml_created_at, ml_created_at),
        updated_at = p_now
    WHERE id = p_id
    RETURNING conversation_id INTO v_conversation;
    IF v_conversation IS NOT NULL AND p_sync_status = 'sent' THEN
        UPDATE post_sale_conversations c
        SET last_message_at = COALESCE(p_ml_created_at, p_now),
            last_message_text = m.message_text,
            last_message_direction = 'seller',
            updated_at = p_now
        FROM post_sale_messages m
        WHERE c.id = v_conversation AND m.id = p_id;
    END IF;
END;
$$;

CREATE OR REPLACE PROCEDURE sp_post_sale_conversation_mark_read(
    p_id uuid, p_now timestamptz)
LANGUAGE sql AS $$
    UPDATE post_sale_conversations
    SET unread_count = 0, updated_at = p_now
    WHERE id = p_id;
$$;

CREATE OR REPLACE PROCEDURE sp_post_sale_conversation_unread_set(
    p_company uuid, p_pack_id text, p_unread_count integer,
    p_now timestamptz)
LANGUAGE sql AS $$
    UPDATE post_sale_conversations
    SET unread_count = GREATEST(COALESCE(p_unread_count, 0), 0),
        updated_at = p_now
    WHERE company_id = p_company AND pack_id = p_pack_id;
$$;

CREATE OR REPLACE PROCEDURE sp_payment_checkout_create(
    p_id uuid, p_email text, p_plan text, p_amount numeric,
    p_currency text, p_external_reference text,
    p_expires_at timestamptz, p_now timestamptz)
LANGUAGE sql AS $$
    INSERT INTO payment_checkouts (
        id, email, plan, amount, currency, external_reference,
        preference_id, init_point, status, expires_at,
        created_at, updated_at)
    VALUES (
        p_id, lower(p_email), p_plan, p_amount, p_currency,
        p_external_reference, '', '', 'pending', p_expires_at,
        p_now, p_now)
    ON CONFLICT (external_reference) DO NOTHING;
$$;

CREATE OR REPLACE PROCEDURE sp_payment_checkout_set_preference(
    p_id uuid, p_preference_id text, p_init_point text,
    p_now timestamptz)
LANGUAGE sql AS $$
    UPDATE payment_checkouts
    SET preference_id = p_preference_id,
        init_point = p_init_point,
        updated_at = p_now
    WHERE id = p_id AND status = 'pending';
$$;

CREATE OR REPLACE PROCEDURE sp_payment_checkout_set_status(
    p_id uuid, p_status text, p_now timestamptz)
LANGUAGE sql AS $$
    UPDATE payment_checkouts
    SET status = p_status, updated_at = p_now
    WHERE id = p_id AND status = 'pending';
$$;

CREATE OR REPLACE FUNCTION sp_payment_checkout_get_open(
    p_email text, p_plan text, p_amount numeric, p_currency text,
    p_now timestamptz)
RETURNS TABLE (
    id uuid, email text, plan text, amount numeric, currency text,
    external_reference text, preference_id text, init_point text,
    status text, expires_at timestamptz, paid_at timestamptz,
    consumed_at timestamptz, created_at timestamptz,
    updated_at timestamptz)
LANGUAGE sql AS $$
    SELECT c.id, c.email, c.plan, c.amount, c.currency,
           c.external_reference, c.preference_id, c.init_point,
           c.status, c.expires_at, c.paid_at, c.consumed_at,
           c.created_at, c.updated_at
    FROM payment_checkouts c
    WHERE lower(c.email) = lower(p_email)
      AND c.plan = p_plan
      AND c.amount = p_amount
      AND c.currency = p_currency
      AND c.status = 'pending'
      AND c.preference_id <> ''
      AND c.init_point <> ''
      AND c.expires_at > p_now
    ORDER BY c.created_at DESC
    LIMIT 1;
$$;

CREATE OR REPLACE FUNCTION sp_payment_checkout_get_by_external_reference(
    p_external_reference text)
RETURNS TABLE (
    id uuid, email text, plan text, amount numeric, currency text,
    external_reference text, preference_id text, init_point text,
    status text, expires_at timestamptz, paid_at timestamptz,
    consumed_at timestamptz, created_at timestamptz,
    updated_at timestamptz)
LANGUAGE sql AS $$
    SELECT c.id, c.email, c.plan, c.amount, c.currency,
           c.external_reference, c.preference_id, c.init_point,
           c.status, c.expires_at, c.paid_at, c.consumed_at,
           c.created_at, c.updated_at
    FROM payment_checkouts c
    WHERE c.external_reference = p_external_reference
    LIMIT 1;
$$;

CREATE OR REPLACE FUNCTION sp_payment_checkout_get_paid(
    p_email text, p_plan text)
RETURNS TABLE (
    id uuid, email text, plan text, amount numeric, currency text,
    external_reference text, preference_id text, init_point text,
    status text, expires_at timestamptz, paid_at timestamptz,
    consumed_at timestamptz, created_at timestamptz,
    updated_at timestamptz)
LANGUAGE sql AS $$
    SELECT c.id, c.email, c.plan, c.amount, c.currency,
           c.external_reference, c.preference_id, c.init_point,
           c.status, c.expires_at, c.paid_at, c.consumed_at,
           c.created_at, c.updated_at
    FROM payment_checkouts c
    WHERE lower(c.email) = lower(p_email)
      AND c.plan = p_plan
      AND c.status = 'paid'
      AND c.consumed_at IS NULL
      AND EXISTS (
          SELECT 1 FROM payment_transactions t
          WHERE t.checkout_id = c.id
            AND t.status = 'approved'
            AND t.currency = c.currency
            AND t.amount >= c.amount)
    ORDER BY c.paid_at DESC NULLS LAST, c.created_at DESC
    LIMIT 1;
$$;

CREATE OR REPLACE FUNCTION sp_payment_checkout_claim_reconciliation(
    p_email text, p_plan text, p_now timestamptz)
RETURNS TABLE (
    id uuid, email text, plan text, amount numeric, currency text,
    external_reference text, preference_id text, init_point text,
    status text, expires_at timestamptz, paid_at timestamptz,
    consumed_at timestamptz, created_at timestamptz,
    updated_at timestamptz)
LANGUAGE plpgsql AS $$
BEGIN
    RETURN QUERY
    UPDATE payment_checkouts c
    SET last_reconciled_at = p_now, updated_at = p_now
    WHERE c.id = (
        SELECT p.id FROM payment_checkouts p
        WHERE lower(p.email) = lower(p_email)
          AND p.plan = p_plan
          AND p.status = 'pending'
          AND (p.last_reconciled_at IS NULL
               OR p.last_reconciled_at <= p_now - interval '30 seconds')
        ORDER BY p.created_at DESC
        LIMIT 1
        FOR UPDATE SKIP LOCKED)
    RETURNING c.id, c.email, c.plan, c.amount, c.currency,
              c.external_reference, c.preference_id, c.init_point,
              c.status, c.expires_at, c.paid_at, c.consumed_at,
              c.created_at, c.updated_at;
END;
$$;

CREATE OR REPLACE PROCEDURE sp_payment_transaction_upsert(
    p_checkout_id uuid, p_provider_payment_id text,
    p_external_reference text, p_email text, p_plan text,
    p_amount numeric, p_currency text, p_status text,
    p_status_detail text, p_approved_at timestamptz,
    p_now timestamptz)
LANGUAGE plpgsql AS $$
BEGIN
    INSERT INTO payment_transactions (
        checkout_id, provider, provider_payment_id,
        external_reference, email, plan, amount, currency,
        status, status_detail, approved_at, created_at, updated_at)
    VALUES (
        p_checkout_id, 'mercadopago', p_provider_payment_id,
        COALESCE(p_external_reference, ''), lower(COALESCE(p_email, '')),
        COALESCE(p_plan, ''), COALESCE(p_amount, 0),
        COALESCE(p_currency, ''), COALESCE(p_status, ''),
        COALESCE(p_status_detail, ''), p_approved_at, p_now, p_now)
    ON CONFLICT (provider, provider_payment_id) DO UPDATE SET
        checkout_id = COALESCE(
            EXCLUDED.checkout_id, payment_transactions.checkout_id),
        external_reference = CASE
            WHEN EXCLUDED.external_reference <> ''
            THEN EXCLUDED.external_reference
            ELSE payment_transactions.external_reference END,
        email = CASE
            WHEN EXCLUDED.email <> '' THEN EXCLUDED.email
            ELSE payment_transactions.email END,
        plan = CASE
            WHEN EXCLUDED.plan <> '' THEN EXCLUDED.plan
            ELSE payment_transactions.plan END,
        amount = EXCLUDED.amount,
        currency = EXCLUDED.currency,
        status = EXCLUDED.status,
        status_detail = EXCLUDED.status_detail,
        approved_at = COALESCE(
            EXCLUDED.approved_at, payment_transactions.approved_at),
        updated_at = p_now;
    IF p_checkout_id IS NOT NULL THEN
        UPDATE payment_checkouts c
        SET status = CASE
                WHEN c.consumed_at IS NOT NULL THEN 'consumed'
                WHEN EXISTS (
                    SELECT 1 FROM payment_transactions t
                    WHERE t.checkout_id = c.id
                      AND t.status = 'approved'
                      AND t.currency = c.currency
                      AND t.amount >= c.amount)
                THEN 'paid'
                WHEN c.status = 'paid' THEN 'pending'
                ELSE c.status END,
            paid_at = CASE
                WHEN EXISTS (
                    SELECT 1 FROM payment_transactions t
                    WHERE t.checkout_id = c.id
                      AND t.status = 'approved'
                      AND t.currency = c.currency
                      AND t.amount >= c.amount)
                THEN COALESCE(c.paid_at, p_approved_at, p_now)
                ELSE c.paid_at END,
            updated_at = p_now
        WHERE c.id = p_checkout_id;
    END IF;
END;
$$;

CREATE OR REPLACE FUNCTION sp_payment_checkout_consume(
    p_email text, p_plan text, p_now timestamptz)
RETURNS boolean
LANGUAGE plpgsql AS $$
DECLARE
    v_updated integer;
BEGIN
    UPDATE payment_checkouts c
    SET status = 'consumed', consumed_at = p_now, updated_at = p_now
    WHERE c.id = (
        SELECT p.id FROM payment_checkouts p
        WHERE lower(p.email) = lower(p_email)
          AND p.plan = p_plan
          AND p.status = 'paid'
          AND p.consumed_at IS NULL
        ORDER BY p.paid_at DESC NULLS LAST, p.created_at DESC
        LIMIT 1
        FOR UPDATE SKIP LOCKED);
    GET DIAGNOSTICS v_updated = ROW_COUNT;
    RETURN v_updated > 0;
END;
$$;

CREATE OR REPLACE PROCEDURE sp_payment_webhook_event_record(
    p_request_id text, p_provider_payment_id text, p_action text,
    p_result text, p_now timestamptz)
LANGUAGE sql AS $$
    INSERT INTO payment_webhook_events (
        provider, request_id, provider_payment_id, action, result,
        received_at)
    VALUES (
        'mercadopago', COALESCE(p_request_id, ''),
        COALESCE(p_provider_payment_id, ''),
        COALESCE(p_action, ''), COALESCE(p_result, ''), p_now)
    ON CONFLICT (provider, request_id) WHERE request_id <> ''
    DO UPDATE SET result = EXCLUDED.result,
                  received_at = EXCLUDED.received_at;
$$;
