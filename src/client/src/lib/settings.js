import { useEffect, useState } from 'react';
import { settingsApi } from '../api/services';

// Shop settings rarely change, so they're fetched once per page load and shared.
let cached = null;
let request = null;

const load = () => {
  request ??= settingsApi.get()
    .then((r) => { cached = r.data.data; return cached; })
    .catch(() => { request = null; return null; });
  return request;
};

/** The shop's settings (e.g. autoConfirmBookings), or null while they load. */
export function useShopSettings() {
  const [settings, setSettings] = useState(cached);
  useEffect(() => {
    if (cached) return undefined;
    let live = true;
    load().then((s) => { if (live && s) setSettings(s); });
    return () => { live = false; };
  }, []);
  return settings;
}
