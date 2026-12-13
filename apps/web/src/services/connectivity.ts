// Состояние связи по реальным запросам. События window online/offline ненадёжны (эмуляция, captive-портал),
// поэтому сеть считается пропавшей, когда сломался запрос, и вернувшейся, когда прошёл «живой» запрос.

type Listener = (online: boolean) => void;
let listener: Listener | null = null;

export const onConnectivityChange = (l: Listener | null) => { listener = l; };
export const reportConnectivity = (online: boolean) => listener?.(online);

/** Справочники отдаёт Service Worker из кэша — успешный ответ не доказывает, что сеть есть. */
export const isCachedByServiceWorker = (url: string) => /^\/api\/(levels|technologies|achievements)(\/|$)/.test(url);
