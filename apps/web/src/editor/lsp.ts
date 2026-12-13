// Клиент языкового сервера: JSON-RPC 2.0 (формат LSP) поверх HTTP POST /api/lsp.
// Сервер без состояния — каждый запрос несёт полный текст программы.

export interface LspPosition { line: number; character: number }
export interface LspRange { start: LspPosition; end: LspPosition }
export interface LspMarkup { kind: string; value: string }

export interface LspCompletionItem {
  label: string; kind: number; detail?: string; documentation?: LspMarkup;
  insertText: string; insertTextFormat: number; sortText: string;
}
export interface LspCompletionList { isIncomplete: boolean; items: LspCompletionItem[] }
export interface LspHover { contents: LspMarkup; range?: LspRange }
export interface LspParameter { label: string; documentation?: LspMarkup }
export interface LspSignature { label: string; documentation?: LspMarkup; parameters: LspParameter[] }
export interface LspSignatureHelp { signatures: LspSignature[]; activeSignature: number; activeParameter: number }
export interface LspDiagnostic { range: LspRange; severity: number; code: string; source: string; message: string }

import { reportConnectivity } from '../services/connectivity';

export class LspUnavailableError extends Error {}

let nextId = 1;

/** Один запрос к языковому серверу. Бросает LspUnavailableError, если сервер недоступен (офлайн, mock-режим). */
export async function lspRequest<T>(method: string, params: unknown, signal?: AbortSignal): Promise<T | null> {
  if (import.meta.env.VITE_API_MODE === 'mock') throw new LspUnavailableError('mock');

  let res: Response;
  try {
    res = await fetch('/api/lsp', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ jsonrpc: '2.0', id: nextId++, method, params }),
      signal
    });
  } catch (e) {
    if ((e as Error).name === 'AbortError') throw e;
    reportConnectivity(false);
    throw new LspUnavailableError('network');
  }
  reportConnectivity(true);
  if (!res.ok) throw new LspUnavailableError(`http ${res.status}`);

  const body = (await res.json()) as { result?: T | null; error?: { message: string } };
  if (body.error) throw new Error(body.error.message);
  return body.result ?? null;
}

export const document = (text: string, line: number, character: number) =>
  ({ textDocument: { text }, position: { line, character } });
