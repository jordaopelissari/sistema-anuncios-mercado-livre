CREATE OR REPLACE FUNCTION fn_uuid_v7() RETURNS uuid
LANGUAGE plpgsql VOLATILE AS $$
DECLARE
    v_ms bigint := (extract(epoch FROM clock_timestamp()) * 1000)::bigint;
    v_bytes bytea := uuid_send(gen_random_uuid());
BEGIN
    v_bytes := set_byte(v_bytes, 0, ((v_ms >> 40) & 255)::integer);
    v_bytes := set_byte(v_bytes, 1, ((v_ms >> 32) & 255)::integer);
    v_bytes := set_byte(v_bytes, 2, ((v_ms >> 24) & 255)::integer);
    v_bytes := set_byte(v_bytes, 3, ((v_ms >> 16) & 255)::integer);
    v_bytes := set_byte(v_bytes, 4, ((v_ms >> 8) & 255)::integer);
    v_bytes := set_byte(v_bytes, 5, (v_ms & 255)::integer);
    v_bytes := set_byte(v_bytes, 6, (get_byte(v_bytes, 6) & 15) | 112);
    v_bytes := set_byte(v_bytes, 8, (get_byte(v_bytes, 8) & 63) | 128);
    RETURN (substr(encode(v_bytes, 'hex'), 1, 8) || '-'
        || substr(encode(v_bytes, 'hex'), 9, 4) || '-'
        || substr(encode(v_bytes, 'hex'), 13, 4) || '-'
        || substr(encode(v_bytes, 'hex'), 17, 4) || '-'
        || substr(encode(v_bytes, 'hex'), 21, 12))::uuid;
END;
$$;

CREATE TABLE IF NOT EXISTS files (
    key uuid NOT NULL DEFAULT fn_uuid_v7(),
    mime_type text NOT NULL,
    content_base64 text NOT NULL DEFAULT '',
    external_url text,
    updated_at timestamp with time zone NOT NULL,
    CONSTRAINT pk_files PRIMARY KEY (key)
);

CREATE TABLE IF NOT EXISTS catalog_lookup (
    id uuid NOT NULL DEFAULT fn_uuid_v7(),
    sku text NOT NULL,
    barcode text NOT NULL,
    title text NOT NULL,
    vehicle text NOT NULL,
    years text NOT NULL,
    side text NOT NULL,
    condition text NOT NULL,
    part_number text NOT NULL,
    oem text NOT NULL,
    price numeric(12,2) NOT NULL,
    stock integer NOT NULL,
    photo_key uuid,
    CONSTRAINT pk_catalog_lookup PRIMARY KEY (id)
);
CREATE INDEX IF NOT EXISTS ix_catalog_lookup_sku ON catalog_lookup (sku);
CREATE INDEX IF NOT EXISTS ix_catalog_lookup_barcode ON catalog_lookup (barcode);

CREATE TABLE IF NOT EXISTS settings (
    id uuid NOT NULL DEFAULT fn_uuid_v7(),
    initial_registration_field text NOT NULL,
    appearance text NOT NULL,
    template_active boolean NOT NULL,
    template_html text,
    template_version integer NOT NULL,
    sale_fee_percent numeric(6,2) NOT NULL,
    items_per_page integer NOT NULL,
    items_per_page_prices integer NOT NULL,
    items_per_page_reports integer NOT NULL,
    items_per_page_republish integer NOT NULL,
    updated_at timestamp with time zone NOT NULL,
    items_per_page_catalog integer NOT NULL DEFAULT 5,
    ml_requests_per_second_per_company double precision,
    ml_max_concurrent_per_company integer,
    ml_max_concurrent_requests integer,
    CONSTRAINT pk_settings PRIMARY KEY (id)
);

CREATE TABLE IF NOT EXISTS credentials (
    id uuid NOT NULL DEFAULT fn_uuid_v7(),
    username text NOT NULL,
    company_id uuid,
    role text NOT NULL,
    password_hash text NOT NULL,
    updated_at timestamp with time zone NOT NULL,
    CONSTRAINT pk_credentials PRIMARY KEY (id)
);

CREATE UNIQUE INDEX IF NOT EXISTS ix_credentials_username ON credentials (username);

CREATE TABLE IF NOT EXISTS companies (
    id uuid NOT NULL DEFAULT fn_uuid_v7(),
    slug text NOT NULL DEFAULT '',
    name text NOT NULL,
    tagline text NOT NULL,
    theme text NOT NULL,
    logo text NOT NULL,
    custom_logo_key uuid,
    super_user_username text NOT NULL,
    super_user_email text,
    super_user_disabled boolean NOT NULL,
    active boolean NOT NULL,
    inactive_reason text,
    photos_per_ad_limit integer NOT NULL,
    max_photos_limit integer NOT NULL,
    ai_confidence_index double precision NOT NULL,
    updated_at timestamp with time zone NOT NULL,
    ml_requests_per_second_override double precision,
    ml_max_concurrent_override integer,
    is_mock boolean NOT NULL DEFAULT false,
    CONSTRAINT pk_companies PRIMARY KEY (id)
);

CREATE TABLE IF NOT EXISTS credential_requests (
    id uuid NOT NULL DEFAULT fn_uuid_v7(),
    company_id uuid NOT NULL,
    username text NOT NULL,
    type text NOT NULL,
    new_username text,
    status text NOT NULL,
    created_at timestamp with time zone NOT NULL,
    CONSTRAINT pk_credential_requests PRIMARY KEY (id)
);

CREATE TABLE IF NOT EXISTS ads (
    id uuid NOT NULL DEFAULT fn_uuid_v7(),
    company_id uuid NOT NULL,
    title text NOT NULL,
    photo_key uuid,
    price numeric(12,2),
    stock integer,
    sku text,
    barcode text,
    part_number text,
    oem_code text,
    ml_id text,
    stage text NOT NULL,
    notes text,
    template_version integer,
    template_active boolean,
    template_republished_at timestamp with time zone,
    market_price numeric(12,2),
    ml_sync_status text,
    ml_sync_message text,
    created_at timestamp with time zone NOT NULL,
    updated_at timestamp with time zone NOT NULL,
    CONSTRAINT pk_ads PRIMARY KEY (id),
    CONSTRAINT fk_ads_companies_company_id FOREIGN KEY (company_id)
        REFERENCES companies (id) ON DELETE CASCADE
);
CREATE INDEX IF NOT EXISTS ix_ads_company_id ON ads (company_id);
CREATE INDEX IF NOT EXISTS ix_ads_company_id_sku ON ads (company_id, sku);

CREATE TABLE IF NOT EXISTS user_permissions (
    id uuid NOT NULL DEFAULT fn_uuid_v7(),
    company_id uuid NOT NULL,
    username text NOT NULL,
    email text,
    can_create_ads boolean NOT NULL,
    can_publish_ads boolean NOT NULL,
    can_change_price boolean NOT NULL,
    can_edit_identity boolean NOT NULL,
    can_edit_banner boolean NOT NULL,
    can_edit_margin boolean NOT NULL,
    can_edit_photo_limit boolean NOT NULL,
    can_edit_ai_index boolean NOT NULL,
    can_validate_price boolean NOT NULL,
    can_view_reports boolean NOT NULL,
    updated_at timestamp with time zone,
    CONSTRAINT pk_user_permissions PRIMARY KEY (id),
    CONSTRAINT fk_user_permissions_companies_company_id FOREIGN KEY (company_id)
        REFERENCES companies (id) ON DELETE CASCADE
);

CREATE UNIQUE INDEX IF NOT EXISTS ix_user_permissions_company_username
    ON user_permissions (company_id, username);

ALTER TABLE settings
    ADD COLUMN IF NOT EXISTS items_per_page_prices integer NOT NULL DEFAULT 10,
    ADD COLUMN IF NOT EXISTS items_per_page_reports integer NOT NULL DEFAULT 10,
    ADD COLUMN IF NOT EXISTS items_per_page_republish integer NOT NULL DEFAULT 10,
    ADD COLUMN IF NOT EXISTS items_per_page_catalog integer NOT NULL DEFAULT 5;
ALTER TABLE ads
    ADD COLUMN IF NOT EXISTS template_republished_at timestamp with time zone;
ALTER TABLE user_permissions
    ADD COLUMN IF NOT EXISTS can_view_reports boolean NOT NULL DEFAULT false;
ALTER TABLE settings
    DROP COLUMN IF EXISTS mock_active,
    DROP COLUMN IF EXISTS api_endpoint,
    DROP COLUMN IF EXISTS mock_endpoint;

ALTER TABLE ads
    ADD COLUMN IF NOT EXISTS condition text NOT NULL DEFAULT 'novo',
    ADD COLUMN IF NOT EXISTS catalog_product_id text,
    ADD COLUMN IF NOT EXISTS catalog_listing boolean NOT NULL DEFAULT false,
    ADD COLUMN IF NOT EXISTS visits integer NOT NULL DEFAULT 0,
    ADD COLUMN IF NOT EXISTS sales_count integer NOT NULL DEFAULT 0,
    ADD COLUMN IF NOT EXISTS published_at timestamp with time zone;
ALTER TABLE user_permissions
    ADD COLUMN IF NOT EXISTS can_answer_questions boolean NOT NULL DEFAULT false,
    ADD COLUMN IF NOT EXISTS can_use_answer_suggestion boolean NOT NULL DEFAULT false;

ALTER TABLE settings
    ADD COLUMN IF NOT EXISTS ml_requests_per_second_per_company double precision,
    ADD COLUMN IF NOT EXISTS ml_max_concurrent_per_company integer,
    ADD COLUMN IF NOT EXISTS ml_max_concurrent_requests integer;
ALTER TABLE companies
    ADD COLUMN IF NOT EXISTS ml_requests_per_second_override double precision,
    ADD COLUMN IF NOT EXISTS ml_max_concurrent_override integer;

CREATE TABLE IF NOT EXISTS ad_questions (
    id uuid NOT NULL DEFAULT fn_uuid_v7(),
    company_id uuid NOT NULL,
    ad_id uuid NOT NULL,
    ml_question_id text NOT NULL,
    buyer_username text NOT NULL,
    question_text text NOT NULL,
    status text NOT NULL DEFAULT 'pending',
    created_at timestamp with time zone NOT NULL,
    updated_at timestamp with time zone NOT NULL,
    CONSTRAINT pk_ad_questions PRIMARY KEY (id),
    CONSTRAINT fk_ad_questions_companies_company_id FOREIGN KEY (company_id)
        REFERENCES companies (id) ON DELETE CASCADE,
    CONSTRAINT fk_ad_questions_ads_ad_id FOREIGN KEY (ad_id)
        REFERENCES ads (id) ON DELETE CASCADE
);
CREATE UNIQUE INDEX IF NOT EXISTS ix_ad_questions_ml_question_id
    ON ad_questions (ml_question_id);
CREATE INDEX IF NOT EXISTS ix_ad_questions_company_status
    ON ad_questions (company_id, status, created_at DESC);
CREATE INDEX IF NOT EXISTS ix_ad_questions_ad_id ON ad_questions (ad_id);
ALTER TABLE ad_questions
    ADD COLUMN IF NOT EXISTS answer_sync_status text NOT NULL DEFAULT '',
    ADD COLUMN IF NOT EXISTS answer_sync_message text NOT NULL DEFAULT '';

CREATE TABLE IF NOT EXISTS ad_question_answers (
    id uuid NOT NULL DEFAULT fn_uuid_v7(),
    question_id uuid NOT NULL,
    answer_text text NOT NULL,
    answered_by text NOT NULL,
    source text NOT NULL DEFAULT 'manual',
    created_at timestamp with time zone NOT NULL,
    CONSTRAINT pk_ad_question_answers PRIMARY KEY (id),
    CONSTRAINT fk_ad_question_answers_question_id FOREIGN KEY (question_id)
        REFERENCES ad_questions (id) ON DELETE CASCADE
);
CREATE INDEX IF NOT EXISTS ix_ad_question_answers_question_id
    ON ad_question_answers (question_id);

CREATE TABLE IF NOT EXISTS competition_readings (
    id uuid NOT NULL DEFAULT fn_uuid_v7(),
    company_id uuid NOT NULL,
    ad_id uuid NOT NULL,
    catalog_product_id text NOT NULL,
    status text NOT NULL,
    price_to_win numeric(12,2),
    current_price numeric(12,2) NOT NULL,
    visit_share double precision NOT NULL DEFAULT 0,
    competitors_sharing_first_place integer NOT NULL DEFAULT 0,
    boosts text NOT NULL DEFAULT '',
    winner_seller text NOT NULL DEFAULT '',
    winner_price numeric(12,2),
    read_at timestamp with time zone NOT NULL,
    CONSTRAINT pk_competition_readings PRIMARY KEY (id),
    CONSTRAINT fk_competition_readings_companies_company_id
        FOREIGN KEY (company_id) REFERENCES companies (id) ON DELETE CASCADE,
    CONSTRAINT fk_competition_readings_ads_ad_id
        FOREIGN KEY (ad_id) REFERENCES ads (id) ON DELETE CASCADE
);
CREATE INDEX IF NOT EXISTS ix_competition_readings_company_ad_read
    ON competition_readings (company_id, ad_id, read_at DESC);

CREATE TABLE IF NOT EXISTS price_diagnostics (
    id uuid NOT NULL DEFAULT fn_uuid_v7(),
    company_id uuid NOT NULL,
    ad_id uuid NOT NULL,
    kind text NOT NULL,
    severity text NOT NULL,
    reason text NOT NULL,
    suggested_price numeric(12,2),
    created_at timestamp with time zone NOT NULL,
    CONSTRAINT pk_price_diagnostics PRIMARY KEY (id),
    CONSTRAINT fk_price_diagnostics_companies_company_id
        FOREIGN KEY (company_id) REFERENCES companies (id) ON DELETE CASCADE,
    CONSTRAINT fk_price_diagnostics_ads_ad_id
        FOREIGN KEY (ad_id) REFERENCES ads (id) ON DELETE CASCADE
);
CREATE UNIQUE INDEX IF NOT EXISTS ix_price_diagnostics_company_ad
    ON price_diagnostics (company_id, ad_id);

CREATE TABLE IF NOT EXISTS user_preferences (
    id uuid NOT NULL DEFAULT fn_uuid_v7(),
    company_id uuid NOT NULL,
    username text NOT NULL,
    preference_key text NOT NULL,
    preference_value text NOT NULL,
    updated_at timestamp with time zone NOT NULL,
    CONSTRAINT pk_user_preferences PRIMARY KEY (id),
    CONSTRAINT fk_user_preferences_companies_company_id
        FOREIGN KEY (company_id) REFERENCES companies (id) ON DELETE CASCADE
);
CREATE UNIQUE INDEX IF NOT EXISTS ix_user_preferences_company_username_key
    ON user_preferences (company_id, username, preference_key);

ALTER TABLE settings
    ADD COLUMN IF NOT EXISTS identity_version integer NOT NULL DEFAULT 0;
UPDATE settings SET appearance = 'preto', identity_version = 2
    WHERE identity_version < 2;

ALTER TABLE user_permissions
    ADD COLUMN IF NOT EXISTS can_connect_mercado_livre boolean NOT NULL DEFAULT false;

CREATE TABLE IF NOT EXISTS ml_connections (
    id uuid NOT NULL DEFAULT fn_uuid_v7(),
    company_id uuid NOT NULL,
    ml_user_id bigint NOT NULL,
    nickname text NOT NULL DEFAULT '',
    scopes text NOT NULL DEFAULT '',
    status text NOT NULL DEFAULT 'connected',
    refresh_token_encrypted text NOT NULL DEFAULT '',
    connected_by text NOT NULL DEFAULT '',
    connected_at timestamp with time zone NOT NULL,
    last_sync_at timestamp with time zone,
    last_error text NOT NULL DEFAULT '',
    updated_at timestamp with time zone NOT NULL,
    CONSTRAINT pk_ml_connections PRIMARY KEY (id),
    CONSTRAINT fk_ml_connections_companies_company_id
        FOREIGN KEY (company_id) REFERENCES companies (id) ON DELETE CASCADE
);
CREATE UNIQUE INDEX IF NOT EXISTS ix_ml_connections_company_id
    ON ml_connections (company_id);
CREATE UNIQUE INDEX IF NOT EXISTS ix_ml_connections_ml_user_id
    ON ml_connections (ml_user_id);

CREATE TABLE IF NOT EXISTS ml_webhook_events (
    id uuid NOT NULL DEFAULT fn_uuid_v7(),
    event_id text NOT NULL,
    topic text NOT NULL DEFAULT '',
    resource text NOT NULL DEFAULT '',
    ml_user_id bigint,
    company_id uuid,
    payload text NOT NULL DEFAULT '',
    status text NOT NULL DEFAULT 'pending',
    attempts integer NOT NULL DEFAULT 0,
    last_error text NOT NULL DEFAULT '',
    received_at timestamp with time zone NOT NULL,
    next_attempt_at timestamp with time zone NOT NULL,
    processed_at timestamp with time zone,
    CONSTRAINT pk_ml_webhook_events PRIMARY KEY (id)
);
CREATE UNIQUE INDEX IF NOT EXISTS ix_ml_webhook_events_event_id
    ON ml_webhook_events (event_id);
CREATE INDEX IF NOT EXISTS ix_ml_webhook_events_pending
    ON ml_webhook_events (status, next_attempt_at);

CREATE TABLE IF NOT EXISTS ml_import_jobs (
    id uuid NOT NULL DEFAULT fn_uuid_v7(),
    company_id uuid NOT NULL,
    kind text NOT NULL DEFAULT 'import',
    status text NOT NULL DEFAULT 'running',
    total_items integer NOT NULL DEFAULT 0,
    imported_items integer NOT NULL DEFAULT 0,
    message text NOT NULL DEFAULT '',
    started_at timestamp with time zone NOT NULL,
    finished_at timestamp with time zone,
    CONSTRAINT pk_ml_import_jobs PRIMARY KEY (id),
    CONSTRAINT fk_ml_import_jobs_companies_company_id
        FOREIGN KEY (company_id) REFERENCES companies (id) ON DELETE CASCADE
);
CREATE INDEX IF NOT EXISTS ix_ml_import_jobs_company_started
    ON ml_import_jobs (company_id, started_at DESC);

CREATE TABLE IF NOT EXISTS ml_outbox_commands (
    id uuid NOT NULL DEFAULT fn_uuid_v7(),
    company_id uuid NOT NULL,
    aggregate_type text NOT NULL,
    aggregate_id uuid NOT NULL,
    command_type text NOT NULL,
    idempotency_key text NOT NULL,
    payload jsonb NOT NULL DEFAULT '{}'::jsonb,
    status text NOT NULL DEFAULT 'pending',
    attempts integer NOT NULL DEFAULT 0,
    last_error text NOT NULL DEFAULT '',
    created_at timestamp with time zone NOT NULL,
    updated_at timestamp with time zone NOT NULL,
    next_attempt_at timestamp with time zone NOT NULL,
    processed_at timestamp with time zone,
    CONSTRAINT pk_ml_outbox_commands PRIMARY KEY (id),
    CONSTRAINT fk_ml_outbox_commands_companies_company_id
        FOREIGN KEY (company_id) REFERENCES companies (id) ON DELETE CASCADE,
    CONSTRAINT ck_ml_outbox_commands_status
        CHECK (status IN ('pending', 'processing', 'done', 'dead'))
);
CREATE UNIQUE INDEX IF NOT EXISTS ix_ml_outbox_commands_idempotency_key
    ON ml_outbox_commands (idempotency_key);
CREATE INDEX IF NOT EXISTS ix_ml_outbox_commands_pending
    ON ml_outbox_commands (status, next_attempt_at, created_at);
CREATE INDEX IF NOT EXISTS ix_ml_outbox_commands_company_aggregate
    ON ml_outbox_commands (company_id, aggregate_type, aggregate_id);

CREATE INDEX IF NOT EXISTS ix_ads_company_ml_id
    ON ads (company_id, ml_id)
    WHERE ml_id IS NOT NULL AND ml_id <> '';

ALTER TABLE companies
    ADD COLUMN IF NOT EXISTS plan text NOT NULL DEFAULT 'complete';
ALTER TABLE user_permissions
    ADD COLUMN IF NOT EXISTS can_use_barcode_lookup boolean NOT NULL DEFAULT false,
    ADD COLUMN IF NOT EXISTS can_use_catalog_dispute boolean NOT NULL DEFAULT false,
    ADD COLUMN IF NOT EXISTS can_use_ai_photo boolean NOT NULL DEFAULT false,
    ADD COLUMN IF NOT EXISTS connection_method text NOT NULL DEFAULT 'password',
    ADD COLUMN IF NOT EXISTS second_factor text NOT NULL DEFAULT 'none';
UPDATE user_permissions
    SET second_factor = 'none'
    WHERE second_factor NOT IN ('none', 'totp');


DO $$
DECLARE
    routine record;
    constraint_row record;
    item record;
    v_old boolean;
BEGIN
    SELECT data_type <> 'uuid' INTO v_old
    FROM information_schema.columns
    WHERE table_schema = 'public' AND table_name = 'companies'
      AND column_name = 'id';
    ALTER TABLE companies ADD COLUMN IF NOT EXISTS slug text NOT NULL DEFAULT '';
    IF NOT v_old THEN
        CREATE UNIQUE INDEX IF NOT EXISTS ix_companies_slug
            ON companies (slug) WHERE slug <> '';
        RETURN;
    END IF;
    FOR routine IN
        SELECT p.oid::regprocedure AS signature
        FROM pg_proc p
        JOIN pg_namespace n ON n.oid = p.pronamespace
        WHERE n.nspname = 'public' AND p.proname LIKE 'sp\_%'
    LOOP
        EXECUTE 'DROP ROUTINE IF EXISTS ' || routine.signature || ' CASCADE';
    END LOOP;
    CREATE TEMP TABLE map_companies (old_key text PRIMARY KEY, new_key uuid NOT NULL) ON COMMIT DROP;
    INSERT INTO map_companies
    SELECT id, CASE id
        WHEN 'uniao' THEN '01a28b99-2802-7002-8000-000000000002'::uuid
        WHEN 'istranhu' THEN '01a28b99-2803-7003-8000-000000000003'::uuid
        WHEN 'vestuario' THEN '01a28b99-2804-7004-8000-000000000004'::uuid
        ELSE fn_uuid_v7() END
    FROM companies;
    INSERT INTO map_companies
    SELECT DISTINCT company_id, fn_uuid_v7() FROM (
        SELECT company_id FROM ads
        UNION SELECT company_id FROM user_permissions
        UNION SELECT company_id FROM credential_requests
        UNION SELECT company_id FROM credentials
        UNION SELECT company_id FROM ad_questions
        UNION SELECT company_id FROM competition_readings
        UNION SELECT company_id FROM price_diagnostics
        UNION SELECT company_id FROM user_preferences
        UNION SELECT company_id FROM ml_connections
        UNION SELECT company_id FROM ml_import_jobs
        UNION SELECT company_id FROM ml_webhook_events) refs
    WHERE company_id IS NOT NULL AND company_id <> ''
      AND company_id NOT IN (SELECT old_key FROM map_companies);
    CREATE TEMP TABLE map_ads (old_key text PRIMARY KEY, new_key uuid NOT NULL) ON COMMIT DROP;
    INSERT INTO map_ads SELECT id::text, fn_uuid_v7() FROM ads;
    INSERT INTO map_ads
    SELECT DISTINCT ad_id::text, fn_uuid_v7() FROM (
        SELECT ad_id FROM ad_questions
        UNION SELECT ad_id FROM competition_readings
        UNION SELECT ad_id FROM price_diagnostics) refs
    WHERE ad_id::text NOT IN (SELECT old_key FROM map_ads);
    CREATE TEMP TABLE map_questions (old_key text PRIMARY KEY, new_key uuid NOT NULL) ON COMMIT DROP;
    INSERT INTO map_questions SELECT id::text, fn_uuid_v7() FROM ad_questions;
    INSERT INTO map_questions
    SELECT DISTINCT question_id::text, fn_uuid_v7() FROM ad_question_answers
    WHERE question_id::text NOT IN (SELECT old_key FROM map_questions);
    CREATE TEMP TABLE map_files (old_key text PRIMARY KEY, new_key uuid NOT NULL) ON COMMIT DROP;
    INSERT INTO map_files
    SELECT key, CASE key
        WHEN 'fotos/alternador' THEN '01a28b99-2864-7064-8006-000000000064'::uuid
        WHEN 'fotos/amortecedor' THEN '01a28b99-2865-7065-8006-000000000065'::uuid
        WHEN 'fotos/amortecedor-diant' THEN '01a28b99-2866-7066-8006-000000000066'::uuid
        WHEN 'fotos/bateria' THEN '01a28b99-2867-7067-8006-000000000067'::uuid
        WHEN 'fotos/bomba' THEN '01a28b99-2868-7068-8006-000000000068'::uuid
        WHEN 'fotos/correia' THEN '01a28b99-2869-7069-8006-000000000069'::uuid
        WHEN 'fotos/embreagem' THEN '01a28b99-286a-706a-8006-00000000006a'::uuid
        WHEN 'fotos/farol' THEN '01a28b99-286b-706b-8006-00000000006b'::uuid
        WHEN 'fotos/pastilha' THEN '01a28b99-286c-706c-8006-00000000006c'::uuid
        WHEN 'fotos/radiador' THEN '01a28b99-286d-706d-8006-00000000006d'::uuid
        WHEN 'fotos/retrovisor' THEN '01a28b99-286e-706e-8006-00000000006e'::uuid
        WHEN 'fotos/notebook' THEN '01a28b99-286f-706f-8006-00000000006f'::uuid
        WHEN 'fotos/gpu' THEN '01a28b99-2870-7070-8007-000000000070'::uuid
        WHEN 'fotos/ssd' THEN '01a28b99-2871-7071-8007-000000000071'::uuid
        WHEN 'fotos/monitor' THEN '01a28b99-2872-7072-8007-000000000072'::uuid
        WHEN 'fotos/ram' THEN '01a28b99-2873-7073-8007-000000000073'::uuid
        WHEN 'logos-padrao/uniao' THEN '01a28b99-2805-7005-8000-000000000005'::uuid
        WHEN 'logos-padrao/istranhu' THEN '01a28b99-2806-7006-8000-000000000006'::uuid
        ELSE fn_uuid_v7() END
    FROM files;
    CREATE TEMP TABLE map_photo (old_key text PRIMARY KEY, new_key uuid NOT NULL) ON COMMIT DROP;
    INSERT INTO map_photo
    SELECT DISTINCT photo_key, CASE photo_key
        WHEN 'alternador' THEN '01a28b99-2864-7064-8006-000000000064'::uuid
        WHEN 'amortecedor' THEN '01a28b99-2865-7065-8006-000000000065'::uuid
        WHEN 'amortecedor-diant' THEN '01a28b99-2866-7066-8006-000000000066'::uuid
        WHEN 'bateria' THEN '01a28b99-2867-7067-8006-000000000067'::uuid
        WHEN 'bomba' THEN '01a28b99-2868-7068-8006-000000000068'::uuid
        WHEN 'correia' THEN '01a28b99-2869-7069-8006-000000000069'::uuid
        WHEN 'embreagem' THEN '01a28b99-286a-706a-8006-00000000006a'::uuid
        WHEN 'farol' THEN '01a28b99-286b-706b-8006-00000000006b'::uuid
        WHEN 'pastilha' THEN '01a28b99-286c-706c-8006-00000000006c'::uuid
        WHEN 'radiador' THEN '01a28b99-286d-706d-8006-00000000006d'::uuid
        WHEN 'retrovisor' THEN '01a28b99-286e-706e-8006-00000000006e'::uuid
        WHEN 'notebook' THEN '01a28b99-286f-706f-8006-00000000006f'::uuid
        WHEN 'gpu' THEN '01a28b99-2870-7070-8007-000000000070'::uuid
        WHEN 'ssd' THEN '01a28b99-2871-7071-8007-000000000071'::uuid
        WHEN 'monitor' THEN '01a28b99-2872-7072-8007-000000000072'::uuid
        WHEN 'ram' THEN '01a28b99-2873-7073-8007-000000000073'::uuid
        ELSE COALESCE((SELECT new_key FROM map_files WHERE old_key = refs.photo_key),
                      fn_uuid_v7()) END
    FROM (
        SELECT photo_key FROM ads
        UNION SELECT photo_key FROM catalog_lookup
        UNION SELECT custom_logo_key FROM companies) refs
    WHERE photo_key IS NOT NULL AND photo_key <> '';
    UPDATE companies SET slug = id WHERE slug = '';
    FOR item IN
        SELECT * FROM (VALUES
            ('companies', 'id', 'map_companies'),
            ('files', 'key', 'map_files'),
            ('ads', 'id', 'map_ads'),
            ('ads', 'company_id', 'map_companies'),
            ('ads', 'photo_key', 'map_photo'),
            ('catalog_lookup', 'photo_key', 'map_photo'),
            ('companies', 'custom_logo_key', 'map_photo'),
            ('credentials', 'company_id', 'map_companies'),
            ('credential_requests', 'company_id', 'map_companies'),
            ('user_permissions', 'company_id', 'map_companies'),
            ('ad_questions', 'id', 'map_questions'),
            ('ad_questions', 'company_id', 'map_companies'),
            ('ad_questions', 'ad_id', 'map_ads'),
            ('ad_question_answers', 'question_id', 'map_questions'),
            ('competition_readings', 'company_id', 'map_companies'),
            ('competition_readings', 'ad_id', 'map_ads'),
            ('price_diagnostics', 'company_id', 'map_companies'),
            ('price_diagnostics', 'ad_id', 'map_ads'),
            ('user_preferences', 'company_id', 'map_companies'),
            ('ml_connections', 'company_id', 'map_companies'),
            ('ml_import_jobs', 'company_id', 'map_companies'),
            ('ml_webhook_events', 'company_id', 'map_companies')
        ) AS v(table_name, column_name, map_name)
    LOOP
        EXECUTE format('ALTER TABLE %I ADD COLUMN %I uuid',
                       item.table_name, item.column_name || '_uuid');
        EXECUTE format(
            'UPDATE %I t SET %I = m.new_key FROM %I m WHERE m.old_key = t.%I::text',
            item.table_name, item.column_name || '_uuid',
            item.map_name, item.column_name);
    END LOOP;
    FOR item IN
        SELECT * FROM (VALUES
            ('catalog_lookup'), ('credentials'), ('credential_requests'),
            ('user_permissions'), ('user_preferences'),
            ('ad_question_answers'), ('competition_readings'),
            ('price_diagnostics'), ('ml_connections'),
            ('ml_webhook_events'), ('ml_import_jobs')
        ) AS v(table_name)
    LOOP
        EXECUTE format('ALTER TABLE %I ADD COLUMN id_uuid uuid', item.table_name);
        EXECUTE format('UPDATE %I SET id_uuid = fn_uuid_v7()', item.table_name);
    END LOOP;
    ALTER TABLE settings ADD COLUMN id_uuid uuid;
    UPDATE settings SET id_uuid = CASE WHEN id = 1
        THEN '01a28b99-2801-7001-8000-000000000001'::uuid ELSE fn_uuid_v7() END;
    FOR constraint_row IN
        SELECT conname, conrelid::regclass AS table_name
        FROM pg_constraint
        WHERE connamespace = 'public'::regnamespace
          AND contype IN ('f', 'p')
          AND conrelid::regclass::text IN (
              'files', 'catalog_lookup', 'settings', 'credentials',
              'companies', 'credential_requests', 'ads', 'user_permissions',
              'ad_questions', 'ad_question_answers', 'competition_readings',
              'price_diagnostics', 'user_preferences', 'ml_connections',
              'ml_webhook_events', 'ml_import_jobs')
        ORDER BY CASE contype WHEN 'f' THEN 0 ELSE 1 END
    LOOP
        EXECUTE format('ALTER TABLE %s DROP CONSTRAINT %I',
                       constraint_row.table_name, constraint_row.conname);
    END LOOP;
    FOR item IN
        SELECT * FROM (VALUES
            ('companies', 'id'), ('files', 'key'), ('ads', 'id'),
            ('ads', 'company_id'), ('ads', 'photo_key'),
            ('catalog_lookup', 'id'), ('catalog_lookup', 'photo_key'),
            ('companies', 'custom_logo_key'), ('credentials', 'id'),
            ('credentials', 'company_id'), ('credential_requests', 'id'),
            ('credential_requests', 'company_id'),
            ('user_permissions', 'id'), ('user_permissions', 'company_id'),
            ('ad_questions', 'id'), ('ad_questions', 'company_id'),
            ('ad_questions', 'ad_id'), ('ad_question_answers', 'id'),
            ('ad_question_answers', 'question_id'),
            ('competition_readings', 'id'),
            ('competition_readings', 'company_id'),
            ('competition_readings', 'ad_id'), ('price_diagnostics', 'id'),
            ('price_diagnostics', 'company_id'),
            ('price_diagnostics', 'ad_id'), ('user_preferences', 'id'),
            ('user_preferences', 'company_id'), ('ml_connections', 'id'),
            ('ml_connections', 'company_id'), ('ml_import_jobs', 'id'),
            ('ml_import_jobs', 'company_id'), ('ml_webhook_events', 'id'),
            ('ml_webhook_events', 'company_id'), ('settings', 'id')
        ) AS v(table_name, column_name)
    LOOP
        EXECUTE format('ALTER TABLE %I DROP COLUMN %I',
                       item.table_name, item.column_name);
        EXECUTE format('ALTER TABLE %I RENAME COLUMN %I TO %I',
                       item.table_name, item.column_name || '_uuid',
                       item.column_name);
    END LOOP;
    FOR item IN
        SELECT * FROM (VALUES
            ('files', 'key'), ('catalog_lookup', 'id'), ('settings', 'id'),
            ('credentials', 'id'), ('companies', 'id'),
            ('credential_requests', 'id'), ('ads', 'id'),
            ('user_permissions', 'id'), ('ad_questions', 'id'),
            ('ad_question_answers', 'id'), ('competition_readings', 'id'),
            ('price_diagnostics', 'id'), ('user_preferences', 'id'),
            ('ml_connections', 'id'), ('ml_webhook_events', 'id'),
            ('ml_import_jobs', 'id')
        ) AS v(table_name, column_name)
    LOOP
        EXECUTE format(
            'ALTER TABLE %I ALTER COLUMN %I SET DEFAULT fn_uuid_v7()',
            item.table_name, item.column_name);
        EXECUTE format('ALTER TABLE %I ALTER COLUMN %I SET NOT NULL',
                       item.table_name, item.column_name);
        EXECUTE format('ALTER TABLE %I ADD CONSTRAINT %I PRIMARY KEY (%I)',
                       item.table_name, 'pk_' || item.table_name,
                       item.column_name);
    END LOOP;
    FOR item IN
        SELECT * FROM (VALUES
            ('ads', 'company_id'), ('credential_requests', 'company_id'),
            ('user_permissions', 'company_id'),
            ('ad_questions', 'company_id'), ('ad_questions', 'ad_id'),
            ('ad_question_answers', 'question_id'),
            ('competition_readings', 'company_id'),
            ('competition_readings', 'ad_id'),
            ('price_diagnostics', 'company_id'),
            ('price_diagnostics', 'ad_id'),
            ('user_preferences', 'company_id'),
            ('ml_connections', 'company_id'),
            ('ml_import_jobs', 'company_id')
        ) AS v(table_name, column_name)
    LOOP
        EXECUTE format('ALTER TABLE %I ALTER COLUMN %I SET NOT NULL',
                       item.table_name, item.column_name);
    END LOOP;
    ALTER TABLE ads ADD CONSTRAINT fk_ads_companies_company_id
        FOREIGN KEY (company_id) REFERENCES companies (id) ON DELETE CASCADE;
    ALTER TABLE user_permissions
        ADD CONSTRAINT fk_user_permissions_companies_company_id
        FOREIGN KEY (company_id) REFERENCES companies (id) ON DELETE CASCADE;
    ALTER TABLE ad_questions
        ADD CONSTRAINT fk_ad_questions_companies_company_id
        FOREIGN KEY (company_id) REFERENCES companies (id) ON DELETE CASCADE;
    ALTER TABLE ad_questions ADD CONSTRAINT fk_ad_questions_ads_ad_id
        FOREIGN KEY (ad_id) REFERENCES ads (id) ON DELETE CASCADE;
    ALTER TABLE ad_question_answers
        ADD CONSTRAINT fk_ad_question_answers_question_id
        FOREIGN KEY (question_id) REFERENCES ad_questions (id) ON DELETE CASCADE;
    ALTER TABLE competition_readings
        ADD CONSTRAINT fk_competition_readings_companies_company_id
        FOREIGN KEY (company_id) REFERENCES companies (id) ON DELETE CASCADE;
    ALTER TABLE competition_readings
        ADD CONSTRAINT fk_competition_readings_ads_ad_id
        FOREIGN KEY (ad_id) REFERENCES ads (id) ON DELETE CASCADE;
    ALTER TABLE price_diagnostics
        ADD CONSTRAINT fk_price_diagnostics_companies_company_id
        FOREIGN KEY (company_id) REFERENCES companies (id) ON DELETE CASCADE;
    ALTER TABLE price_diagnostics
        ADD CONSTRAINT fk_price_diagnostics_ads_ad_id
        FOREIGN KEY (ad_id) REFERENCES ads (id) ON DELETE CASCADE;
    ALTER TABLE user_preferences
        ADD CONSTRAINT fk_user_preferences_companies_company_id
        FOREIGN KEY (company_id) REFERENCES companies (id) ON DELETE CASCADE;
    ALTER TABLE ml_connections
        ADD CONSTRAINT fk_ml_connections_companies_company_id
        FOREIGN KEY (company_id) REFERENCES companies (id) ON DELETE CASCADE;
    ALTER TABLE ml_import_jobs
        ADD CONSTRAINT fk_ml_import_jobs_companies_company_id
        FOREIGN KEY (company_id) REFERENCES companies (id) ON DELETE CASCADE;
    CREATE UNIQUE INDEX IF NOT EXISTS ix_companies_slug
        ON companies (slug) WHERE slug <> '';
    CREATE INDEX IF NOT EXISTS ix_ads_company_id ON ads (company_id);
    CREATE INDEX IF NOT EXISTS ix_ads_company_id_sku ON ads (company_id, sku);
    CREATE INDEX IF NOT EXISTS ix_ads_company_ml_id
        ON ads (company_id, ml_id) WHERE ml_id IS NOT NULL AND ml_id <> '';
    CREATE UNIQUE INDEX IF NOT EXISTS ix_user_permissions_company_username
        ON user_permissions (company_id, username);
    CREATE INDEX IF NOT EXISTS ix_ad_questions_company_status
        ON ad_questions (company_id, status, created_at DESC);
    CREATE INDEX IF NOT EXISTS ix_ad_questions_ad_id ON ad_questions (ad_id);
    CREATE INDEX IF NOT EXISTS ix_ad_question_answers_question_id
        ON ad_question_answers (question_id);
    CREATE INDEX IF NOT EXISTS ix_competition_readings_company_ad_read
        ON competition_readings (company_id, ad_id, read_at DESC);
    CREATE UNIQUE INDEX IF NOT EXISTS ix_price_diagnostics_company_ad
        ON price_diagnostics (company_id, ad_id);
    CREATE UNIQUE INDEX IF NOT EXISTS ix_user_preferences_company_username_key
        ON user_preferences (company_id, username, preference_key);
    CREATE UNIQUE INDEX IF NOT EXISTS ix_ml_connections_company_id
        ON ml_connections (company_id);
    CREATE INDEX IF NOT EXISTS ix_ml_import_jobs_company_started
        ON ml_import_jobs (company_id, started_at DESC);
END;
$$;

INSERT INTO credentials (username, company_id, role, password_hash, updated_at)
VALUES ('otavio.admin', NULL, 'admin', 'locked-keycloak-only', now()),
       ('jordao.admin', NULL, 'admin', 'locked-keycloak-only', now())
ON CONFLICT (username) DO UPDATE
    SET company_id = NULL, role = 'admin', updated_at = now();
DELETE FROM credentials WHERE username = 'admin' AND role = 'admin';

ALTER TABLE ml_import_jobs
    ADD COLUMN IF NOT EXISTS kind text NOT NULL DEFAULT 'import';
ALTER TABLE companies
    ADD COLUMN IF NOT EXISTS is_mock boolean NOT NULL DEFAULT false;
ALTER TABLE files
    ADD COLUMN IF NOT EXISTS external_url text;
UPDATE companies SET is_mock = true
WHERE id IN ('01a28b99-2802-7002-8000-000000000002',
             '01a28b99-2803-7003-8000-000000000003',
             '01a28b99-2804-7004-8000-000000000004');

CREATE TABLE IF NOT EXISTS manager_access_links (
    id uuid NOT NULL DEFAULT fn_uuid_v7(),
    company_id uuid NOT NULL,
    username text NOT NULL,
    token_hash text NOT NULL,
    created_by text NOT NULL DEFAULT '',
    created_at timestamp with time zone NOT NULL,
    expires_at timestamp with time zone NOT NULL,
    consumed_at timestamp with time zone,
    revoked_at timestamp with time zone,
    CONSTRAINT pk_manager_access_links PRIMARY KEY (id),
    CONSTRAINT fk_manager_access_links_companies_company_id
        FOREIGN KEY (company_id) REFERENCES companies (id)
        ON DELETE CASCADE
);
CREATE UNIQUE INDEX IF NOT EXISTS ix_manager_access_links_token_hash
    ON manager_access_links (token_hash);
CREATE INDEX IF NOT EXISTS ix_manager_access_links_company_expires
    ON manager_access_links (company_id, expires_at DESC);

CREATE TABLE IF NOT EXISTS post_sale_conversations (
    id uuid NOT NULL DEFAULT fn_uuid_v7(),
    company_id uuid NOT NULL,
    pack_id text NOT NULL,
    order_id text NOT NULL DEFAULT '',
    buyer_id bigint NOT NULL DEFAULT 0,
    buyer_nickname text NOT NULL DEFAULT '',
    recipient_user_id bigint NOT NULL DEFAULT 0,
    product_title text NOT NULL DEFAULT '',
    ml_item_id text NOT NULL DEFAULT '',
    order_status text NOT NULL DEFAULT '',
    shipment_status text NOT NULL DEFAULT '',
    shipment_substatus text NOT NULL DEFAULT '',
    handling_deadline timestamp with time zone,
    unread_count integer NOT NULL DEFAULT 0,
    last_message_at timestamp with time zone,
    last_message_text text NOT NULL DEFAULT '',
    last_message_direction text NOT NULL DEFAULT '',
    created_at timestamp with time zone NOT NULL,
    updated_at timestamp with time zone NOT NULL,
    CONSTRAINT pk_post_sale_conversations PRIMARY KEY (id),
    CONSTRAINT fk_post_sale_conversations_companies_company_id
        FOREIGN KEY (company_id) REFERENCES companies (id)
        ON DELETE CASCADE
);
CREATE UNIQUE INDEX IF NOT EXISTS ix_post_sale_conversations_company_pack
    ON post_sale_conversations (company_id, pack_id);
CREATE INDEX IF NOT EXISTS ix_post_sale_conversations_company_last
    ON post_sale_conversations
        (company_id, unread_count DESC, last_message_at DESC);

CREATE TABLE IF NOT EXISTS post_sale_messages (
    id uuid NOT NULL DEFAULT fn_uuid_v7(),
    company_id uuid NOT NULL,
    conversation_id uuid NOT NULL,
    ml_message_id text NOT NULL DEFAULT '',
    direction text NOT NULL DEFAULT '',
    sender_user_id bigint NOT NULL DEFAULT 0,
    recipient_user_id bigint NOT NULL DEFAULT 0,
    message_text text NOT NULL DEFAULT '',
    sync_status text NOT NULL DEFAULT '',
    sync_message text NOT NULL DEFAULT '',
    sent_by text NOT NULL DEFAULT '',
    ml_created_at timestamp with time zone,
    created_at timestamp with time zone NOT NULL,
    updated_at timestamp with time zone NOT NULL,
    CONSTRAINT pk_post_sale_messages PRIMARY KEY (id),
    CONSTRAINT fk_post_sale_messages_companies_company_id
        FOREIGN KEY (company_id) REFERENCES companies (id)
        ON DELETE CASCADE,
    CONSTRAINT fk_post_sale_messages_conversation_id
        FOREIGN KEY (conversation_id)
        REFERENCES post_sale_conversations (id) ON DELETE CASCADE,
    CONSTRAINT ck_post_sale_messages_direction
        CHECK (direction IN ('buyer', 'seller', 'agent')),
    CONSTRAINT ck_post_sale_messages_sync_status
        CHECK (sync_status IN
            ('', 'queued', 'sending', 'sent', 'failed'))
);
CREATE UNIQUE INDEX IF NOT EXISTS ix_post_sale_messages_company_ml_id
    ON post_sale_messages (company_id, ml_message_id)
    WHERE ml_message_id <> '';
CREATE INDEX IF NOT EXISTS ix_post_sale_messages_conversation_created
    ON post_sale_messages
        (conversation_id, ml_created_at, created_at, id);

ALTER TABLE companies
    ADD COLUMN IF NOT EXISTS initial_registration_field text,
    ADD COLUMN IF NOT EXISTS appearance text,
    ADD COLUMN IF NOT EXISTS template_active boolean,
    ADD COLUMN IF NOT EXISTS template_html text,
    ADD COLUMN IF NOT EXISTS template_version integer,
    ADD COLUMN IF NOT EXISTS sale_fee_percent numeric(6,2),
    ADD COLUMN IF NOT EXISTS items_per_page integer,
    ADD COLUMN IF NOT EXISTS items_per_page_prices integer,
    ADD COLUMN IF NOT EXISTS items_per_page_reports integer,
    ADD COLUMN IF NOT EXISTS items_per_page_republish integer,
    ADD COLUMN IF NOT EXISTS items_per_page_catalog integer;
UPDATE companies c SET
    initial_registration_field = s.initial_registration_field,
    appearance = s.appearance,
    template_active = s.template_active,
    template_html = COALESCE(s.template_html, ''),
    template_version = s.template_version,
    sale_fee_percent = s.sale_fee_percent,
    items_per_page = s.items_per_page,
    items_per_page_prices = s.items_per_page_prices,
    items_per_page_reports = s.items_per_page_reports,
    items_per_page_republish = s.items_per_page_republish,
    items_per_page_catalog = s.items_per_page_catalog
FROM settings s
WHERE s.id = '01a28b99-2801-7001-8000-000000000001'
  AND c.initial_registration_field IS NULL;
UPDATE companies SET
    initial_registration_field = 'fotos',
    appearance = 'preto',
    template_active = true,
    template_html = '',
    template_version = 1,
    sale_fee_percent = 17,
    items_per_page = 10,
    items_per_page_prices = 10,
    items_per_page_reports = 10,
    items_per_page_republish = 10,
    items_per_page_catalog = 5
WHERE initial_registration_field IS NULL;
ALTER TABLE companies
    ALTER COLUMN initial_registration_field SET DEFAULT 'fotos',
    ALTER COLUMN initial_registration_field SET NOT NULL,
    ALTER COLUMN appearance SET DEFAULT 'preto',
    ALTER COLUMN appearance SET NOT NULL,
    ALTER COLUMN template_active SET DEFAULT true,
    ALTER COLUMN template_active SET NOT NULL,
    ALTER COLUMN template_html SET DEFAULT '',
    ALTER COLUMN template_html SET NOT NULL,
    ALTER COLUMN template_version SET DEFAULT 1,
    ALTER COLUMN template_version SET NOT NULL,
    ALTER COLUMN sale_fee_percent SET DEFAULT 17,
    ALTER COLUMN sale_fee_percent SET NOT NULL,
    ALTER COLUMN items_per_page SET DEFAULT 10,
    ALTER COLUMN items_per_page SET NOT NULL,
    ALTER COLUMN items_per_page_prices SET DEFAULT 10,
    ALTER COLUMN items_per_page_prices SET NOT NULL,
    ALTER COLUMN items_per_page_reports SET DEFAULT 10,
    ALTER COLUMN items_per_page_reports SET NOT NULL,
    ALTER COLUMN items_per_page_republish SET DEFAULT 10,
    ALTER COLUMN items_per_page_republish SET NOT NULL,
    ALTER COLUMN items_per_page_catalog SET DEFAULT 5,
    ALTER COLUMN items_per_page_catalog SET NOT NULL;

CREATE TABLE IF NOT EXISTS payment_checkouts (
    id uuid NOT NULL DEFAULT fn_uuid_v7(),
    email text NOT NULL,
    plan text NOT NULL,
    amount numeric(12,2) NOT NULL,
    currency text NOT NULL DEFAULT 'BRL',
    external_reference text NOT NULL,
    preference_id text NOT NULL DEFAULT '',
    init_point text NOT NULL DEFAULT '',
    status text NOT NULL DEFAULT 'pending',
    expires_at timestamp with time zone NOT NULL,
    paid_at timestamp with time zone,
    consumed_at timestamp with time zone,
    last_reconciled_at timestamp with time zone,
    created_at timestamp with time zone NOT NULL,
    updated_at timestamp with time zone NOT NULL,
    CONSTRAINT pk_payment_checkouts PRIMARY KEY (id),
    CONSTRAINT ck_payment_checkouts_plan
        CHECK (plan IN ('basic', 'medium', 'complete')),
    CONSTRAINT ck_payment_checkouts_amount CHECK (amount > 0),
    CONSTRAINT ck_payment_checkouts_status
        CHECK (status IN
            ('pending', 'paid', 'failed', 'expired', 'consumed'))
);
CREATE UNIQUE INDEX IF NOT EXISTS ix_payment_checkouts_external_reference
    ON payment_checkouts (external_reference);
CREATE INDEX IF NOT EXISTS ix_payment_checkouts_email_plan_status
    ON payment_checkouts (lower(email), plan, status, created_at DESC);

CREATE TABLE IF NOT EXISTS payment_transactions (
    id uuid NOT NULL DEFAULT fn_uuid_v7(),
    checkout_id uuid,
    provider text NOT NULL DEFAULT 'mercadopago',
    provider_payment_id text NOT NULL,
    external_reference text NOT NULL DEFAULT '',
    email text NOT NULL DEFAULT '',
    plan text NOT NULL DEFAULT '',
    amount numeric(12,2) NOT NULL DEFAULT 0,
    currency text NOT NULL DEFAULT '',
    status text NOT NULL DEFAULT '',
    status_detail text NOT NULL DEFAULT '',
    approved_at timestamp with time zone,
    created_at timestamp with time zone NOT NULL,
    updated_at timestamp with time zone NOT NULL,
    CONSTRAINT pk_payment_transactions PRIMARY KEY (id),
    CONSTRAINT fk_payment_transactions_checkout_id
        FOREIGN KEY (checkout_id) REFERENCES payment_checkouts (id)
        ON DELETE SET NULL
);
CREATE UNIQUE INDEX IF NOT EXISTS ix_payment_transactions_provider_payment
    ON payment_transactions (provider, provider_payment_id);
CREATE INDEX IF NOT EXISTS ix_payment_transactions_external_reference
    ON payment_transactions (external_reference);
CREATE INDEX IF NOT EXISTS ix_payment_transactions_checkout_status
    ON payment_transactions (checkout_id, status);

CREATE TABLE IF NOT EXISTS payment_webhook_events (
    id uuid NOT NULL DEFAULT fn_uuid_v7(),
    provider text NOT NULL DEFAULT 'mercadopago',
    request_id text NOT NULL DEFAULT '',
    provider_payment_id text NOT NULL DEFAULT '',
    action text NOT NULL DEFAULT '',
    result text NOT NULL DEFAULT '',
    received_at timestamp with time zone NOT NULL,
    CONSTRAINT pk_payment_webhook_events PRIMARY KEY (id)
);
CREATE UNIQUE INDEX IF NOT EXISTS ix_payment_webhook_events_request
    ON payment_webhook_events (provider, request_id)
    WHERE request_id <> '';
CREATE INDEX IF NOT EXISTS ix_payment_webhook_events_payment
    ON payment_webhook_events (provider_payment_id, received_at DESC);
