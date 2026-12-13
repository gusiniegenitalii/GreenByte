import { StrictMode } from 'react';
import { createRoot } from 'react-dom/client';
import './editor/monacoSetup';
import './styles.css';
import { App } from './app/App';
import { initPwa } from './pwa';

createRoot(document.getElementById('root')!).render(
  <StrictMode><App /></StrictMode>
);

initPwa();
