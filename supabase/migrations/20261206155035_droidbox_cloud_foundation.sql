create table public.profiles (
  user_id uuid primary key references auth.users(id) on delete cascade,
  display_name text check (display_name is null or char_length(display_name) <= 80),
  avatar_url text check (avatar_url is null or char_length(avatar_url) <= 2048),
  created_at timestamptz not null default now(),
  updated_at timestamptz not null default now()
);

create table public.devices (
  id uuid primary key default gen_random_uuid(),
  user_id uuid not null references auth.users(id) on delete cascade,
  device_key text not null check (char_length(device_key) between 16 and 128),
  device_name text not null check (char_length(device_name) between 1 and 100),
  platform text not null default 'windows' check (platform in ('windows')),
  app_version text,
  last_seen_at timestamptz not null default now(),
  created_at timestamptz not null default now(),
  unique (user_id, device_key),
  unique (id, user_id)
);

create table public.app_library (
  id uuid primary key default gen_random_uuid(),
  user_id uuid not null references auth.users(id) on delete cascade,
  device_id uuid,
  package_name text not null check (char_length(package_name) between 1 and 255),
  display_name text check (display_name is null or char_length(display_name) <= 160),
  version_name text check (version_name is null or char_length(version_name) <= 80),
  version_code bigint check (version_code is null or version_code >= 0),
  source text not null default 'unknown' check (source in ('local_import', 'store', 'unknown')),
  created_at timestamptz not null default now(),
  updated_at timestamptz not null default now(),
  constraint app_library_device_owner_fk
    foreign key (device_id, user_id)
    references public.devices(id, user_id)
    on delete cascade
);

create unique index app_library_device_package_unique
  on public.app_library (user_id, device_id, package_name)
  where device_id is not null;

create unique index app_library_account_package_unique
  on public.app_library (user_id, package_name)
  where device_id is null;

create index devices_user_id_idx on public.devices(user_id);
create index app_library_user_id_idx on public.app_library(user_id);

create table public.user_preferences (
  user_id uuid primary key references auth.users(id) on delete cascade,
  preferences jsonb not null default '{}'::jsonb
    check (jsonb_typeof(preferences) = 'object'),
  updated_at timestamptz not null default now()
);

alter table public.profiles enable row level security;
alter table public.devices enable row level security;
alter table public.app_library enable row level security;
alter table public.user_preferences enable row level security;

create policy "Users can read their own profile"
  on public.profiles for select to authenticated
  using ((select auth.uid()) = user_id);
create policy "Users can create their own profile"
  on public.profiles for insert to authenticated
  with check ((select auth.uid()) = user_id);
create policy "Users can update their own profile"
  on public.profiles for update to authenticated
  using ((select auth.uid()) = user_id)
  with check ((select auth.uid()) = user_id);
create policy "Users can delete their own profile"
  on public.profiles for delete to authenticated
  using ((select auth.uid()) = user_id);

create policy "Users can manage their own devices"
  on public.devices for all to authenticated
  using ((select auth.uid()) = user_id)
  with check ((select auth.uid()) = user_id);

create policy "Users can manage their own app library"
  on public.app_library for all to authenticated
  using ((select auth.uid()) = user_id)
  with check ((select auth.uid()) = user_id);

create policy "Users can manage their own preferences"
  on public.user_preferences for all to authenticated
  using ((select auth.uid()) = user_id)
  with check ((select auth.uid()) = user_id);

grant usage on schema public to authenticated;
grant select, insert, update, delete on
  public.profiles,
  public.devices,
  public.app_library,
  public.user_preferences
to authenticated;
