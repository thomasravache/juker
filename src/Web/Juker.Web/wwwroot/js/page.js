// @ts-check

/**
 * Os formulários de toda página (SPEC-0048): `data-once` no botão manda um envio só, e `data-confirm` no formulário pergunta
 * antes. Escuta no `document` porque o trecho ao vivo troca os botões. Sem este arquivo, o formulário envia direto.
 */

// Em milissegundos.
const RELEASE_AFTER = 10_000;
const TIME_TO_READ = 500;

/** @typedef {{ form: HTMLFormElement, button: HTMLButtonElement | null, askedAt: number }} Sending */

/**
 * O que fazer com um envio. `stop`: não sai; `ask`: abrir a pergunta; `send`: sai.
 * @param {boolean} isOffline se o aviso de conexão está à vista
 * @param {boolean} isHeld se o mesmo formulário acabou de sair
 * @param {boolean} needsAnswer se tem pergunta e a pessoa ainda não confirmou
 * @returns {'stop' | 'ask' | 'send'}
 */
export function nextStep(isOffline, isHeld, needsAnswer) {
  if (isOffline || isHeld) {
    return 'stop';
  }

  return needsAnswer ? 'ask' : 'send';
}

/**
 * Os formulários que saíram há pouco, cada um com a função que religa o botão dele.
 * @type {Map<HTMLFormElement, () => void>}
 */
const held = new Map();

/**
 * O envio que espera a resposta da pergunta aberta.
 * @type {Sending | null}
 */
let asked = null;

/**
 * O formulário que a pessoa acabou de confirmar.
 * @type {HTMLFormElement | null}
 */
let confirmed = null;

/** @param {SubmitEvent} event */
function onSubmit(event) {
  const form = /** @type {HTMLFormElement} */ (event.target);
  if (form.method === 'dialog') {
    onAnswer(event);
    return;
  }

  // O iPhone de antes do iOS 15.4 não diz qual botão enviou.
  const button = /** @type {HTMLButtonElement | null} */ (event.submitter ?? form.querySelector('button[data-once]'));
  const question = form.dataset.confirm;
  const step = nextStep(isOffline(), held.has(form), question !== undefined && form !== confirmed && canAsk());
  if (step !== 'send') {
    event.preventDefault();
  }

  if (step === 'ask') {
    /** @type {HTMLDialogElement} */ (document.getElementById(question ?? '')).showModal();
    asked = { form, button, askedAt: performance.now() };
  } else if (step === 'send' && button?.hasAttribute('data-once')) {
    hold(form, button);
  }
}

/**
 * A pessoa tocou num botão da pergunta, que ainda está aberta: o trecho não troca o formulário no meio.
 * @param {SubmitEvent} event
 */
function onAnswer(event) {
  if (asked === null) {
    return;
  }

  const { form, button, askedAt } = asked;
  if (performance.now() - askedAt < TIME_TO_READ) {
    event.preventDefault(); // É o resto do toque duplo que abriu a pergunta: ela continua aberta.
    return;
  }

  asked = null;
  if (/** @type {HTMLButtonElement | null} */ (event.submitter)?.value === 'confirmar') {
    confirmed = form;
    try {
      form.requestSubmit(button); // Passa de novo pelo onSubmit, antes da linha de baixo.
    } finally {
      confirmed = null;
    }
  }
}

/** Se o navegador sabe perguntar e enviar depois da resposta. O iPhone sabe desde o iOS 16; antes, envia sem perguntar. */
function canAsk() {
  return 'requestSubmit' in HTMLFormElement.prototype && 'showModal' in document.createElement('dialog');
}

/**
 * Segura o formulário e desliga o botão até a hora de religar.
 * @param {HTMLFormElement} form
 * @param {HTMLButtonElement} button
 */
function hold(form, button) {
  // Só depois deste evento: botão desligado agora ficaria fora do que o formulário manda.
  const turnOff = setTimeout(() => { button.disabled = true; });
  const turnOn = setTimeout(release, RELEASE_AFTER);
  held.set(form, release);

  function release() {
    clearTimeout(turnOff);
    clearTimeout(turnOn);
    button.disabled = false;
    held.delete(form);
  }
}

function isOffline() {
  return document.querySelector('.live-offline:not([hidden])') !== null;
}

if (typeof document !== 'undefined') {
  document.addEventListener('submit', onSubmit);
  window.addEventListener('pageshow', event => {
    // Só na volta pelo histórico. Na abertura, este evento pode vir depois de um toque rápido e soltaria o segundo.
    if (event.persisted) {
      held.forEach(release => release());
    }
  });
}
