create or replace function public.handle_new_droidbox_user()
returns trigger
language plpgsql
security definer
set search_path = ''
as $$
begin
  insert into public.profiles (user_id, display_name)
  values (
    new.id,
    left(nullif(trim(new.raw_user_meta_data ->> 'display_name'), ''), 80)
  )
  on conflict (user_id) do nothing;
  return new;
end;
$$;

revoke all on function public.handle_new_droidbox_user() from public, anon, authenticated;

create trigger on_auth_user_created_droidbox
  after insert on auth.users
  for each row execute function public.handle_new_droidbox_user();

create or replace function public.set_droidbox_updated_at()
returns trigger
language plpgsql
set search_path = ''
as $$
begin
  new.updated_at = now();
  return new;
end;
$$;

revoke all on function public.set_droidbox_updated_at() from public, anon, authenticated;

create trigger profiles_set_updated_at
  before update on public.profiles
  for each row execute function public.set_droidbox_updated_at();

create trigger app_library_set_updated_at
  before update on public.app_library
  for each row execute function public.set_droidbox_updated_at();

create trigger user_preferences_set_updated_at
  before update on public.user_preferences
  for each row execute function public.set_droidbox_updated_at();
