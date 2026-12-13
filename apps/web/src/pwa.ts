// Регистрация Service Worker, установка приложения и отслеживание сети.
import { registerSW } from 'virtual:pwa-register';
import { useGame } from './store/gameStore';
import { onConnectivityChange } from './services/connectivity';

interface InstallPromptEvent extends Event {
  prompt: () => Promise<void>;
  userChoice: Promise<{ outcome: 'accepted' | 'dismissed' }>;
}

let deferredPrompt: InstallPromptEvent | null = null;

const isStandalone = () =>
  window.matchMedia('(display-mode: standalone)').matches || (navigator as { standalone?: boolean }).standalone === true;

/** Показывает системный диалог установки (если браузер его предлагает). */
export async function installApp(): Promise<void> {
  if (!deferredPrompt) return;
  await deferredPrompt.prompt();
  await deferredPrompt.userChoice;
  deferredPrompt = null;
  useGame.getState().setCanInstall(false);
}

export function initPwa(): void {
  const store = useGame.getState;

  // ---- Service Worker: офлайн-кэш и обновления «по кнопке» (не прерываем работу игрока) ----
  const updateSW = registerSW({
    onNeedRefresh() { store().setUpdateReady(() => void updateSW(true)); },
    onOfflineReady() { store().pushToast('info', 'Приложение готово к работе без сети'); },
    onRegisterError(error) { console.warn('Service Worker не зарегистрирован', error); }
  });

  // ---- установка ----
  window.addEventListener('beforeinstallprompt', e => {
    e.preventDefault();                       // собственная кнопка вместо стандартной мини-панели
    deferredPrompt = e as InstallPromptEvent;
    if (!isStandalone()) store().setCanInstall(true);
  });
  window.addEventListener('appinstalled', () => {
    deferredPrompt = null;
    store().setCanInstall(false);
    store().pushToast('info', 'GREENBYTE установлен на устройство');
  });

  // ---- потеря и возврат соединения ----
  // единая точка: уведомление и обновление профиля — только при смене состояния
  const setOnline = (online: boolean) => {
    if (store().online === online) return;
    store().setOnline(online);
    if (online) {
      store().pushToast('info', 'Соединение восстановлено');
      void store().refreshPlayer();
    }
  };
  window.addEventListener('offline', () => setOnline(false));
  window.addEventListener('online', () => setOnline(true));
  onConnectivityChange(setOnline);
}
