-- DroidBox cloud RLS smoke test
-- Run in Supabase SQL Editor as postgres / project owner.
-- All synthetic Auth users and application rows are rolled back at the end.
-- This validates signup profile creation, authenticated owner access,
-- cross-user row isolation, and the metadata-sync preference path.

begin;

insert into auth.users (
  id, aud, role, email, email_confirmed_at,
  raw_user_meta_data, created_at, updated_at
) values
  ('10000000-0000-4000-8000-000000000001','authenticated','authenticated','rls-a@example.invalid',now(),'{"display_name":"RLS Test A"}'::jsonb,now(),now()),
  ('10000000-0000-4000-8000-000000000002','authenticated','authenticated','rls-b@example.invalid',now(),'{"display_name":"RLS Test B"}'::jsonb,now(),now());

insert into public.devices (user_id,device_key,device_name)
values
  ('10000000-0000-4000-8000-000000000001','rls-device-a-key-000000000001','RLS Test Device A'),
  ('10000000-0000-4000-8000-000000000002','rls-device-b-key-000000000002','RLS Test Device B');

insert into public.app_library (user_id,device_id,package_name,display_name,source)
select user_id,id,'com.example.rlstest.other','Other User App','local_import'
from public.devices
where user_id='10000000-0000-4000-8000-000000000002';

set local role authenticated;
select set_config('request.jwt.claim.sub','10000000-0000-4000-8000-000000000001',true);

insert into public.devices (user_id,device_key,device_name)
values ('10000000-0000-4000-8000-000000000001','rls-device-a-key-000000000003','RLS Test Device A2');

insert into public.app_library (
  user_id,device_id,package_name,display_name,version_name,version_code,source
)
select
  '10000000-0000-4000-8000-000000000001',
  id,
  'com.example.rlstest',
  'RLS Test App',
  '1.0',
  1,
  'local_import'
from public.devices
where user_id='10000000-0000-4000-8000-000000000001'
order by created_at desc
limit 1;

insert into public.user_preferences (user_id,preferences)
values ('10000000-0000-4000-8000-000000000001','{"app_metadata_sync_enabled":true}'::jsonb)
on conflict (user_id) do update set preferences=excluded.preferences;

select jsonb_build_object(
  'profile_auto_created', (select count(*)=1 from public.profiles where user_id='10000000-0000-4000-8000-000000000001'),
  'own_devices_visible', (select count(*)=2 from public.devices where user_id='10000000-0000-4000-8000-000000000001'),
  'other_user_devices_hidden', (select count(*)=0 from public.devices where user_id='10000000-0000-4000-8000-000000000002'),
  'other_user_apps_hidden', (select count(*)=0 from public.app_library where user_id='10000000-0000-4000-8000-000000000002'),
  'own_app_metadata_inserted', (select count(*)=1 from public.app_library where user_id='10000000-0000-4000-8000-000000000001'),
  'own_sync_preference_visible', (select preferences->>'app_metadata_sync_enabled'='true' from public.user_preferences where user_id='10000000-0000-4000-8000-000000000001')
) as rls_smoke_test;

rollback;
