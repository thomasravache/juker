// @ts-check

/**
 * A decisão da TV (SPEC-0045, seção 6): entra o que aconteceu, sai o que fazer. Aqui não há página, rede nem relógio: a hora
 * é o `at` de cada evento, em segundos, e quem chama executa os comandos, na ordem.
 *
 * As funções de `TvCore` seguem a ordem das linhas da tabela da spec.
 */

/**
 * @typedef {'soundBlocked' | 'playerNotReady'} Problem
 * @typedef {'unavailable' | 'broken'} PlayerFailure
 *
 * @typedef {{ type: 'tick', at: number }} TickEvent
 * @typedef {{ type: 'player', at: number, videoId: string, status: 'unstarted' | 'playing' | 'paused' | 'ended',
 *   position: number }} PlayerEvent
 * @typedef {{ type: 'error', at: number, videoId: string, failure: PlayerFailure }} ErrorEvent
 * @typedef {{ type: 'answer', at: number, body: Answer }} AnswerEvent
 * @typedef {{ type: 'silence', at: number }} SilenceEvent
 * @typedef {{ type: 'problem', at: number, problem: Problem | null }} ProblemEvent
 * @typedef {TickEvent | PlayerEvent | ErrorEvent | AnswerEvent | SilenceEvent | ProblemEvent} TvEvent
 */

/**
 * O corpo e a resposta de `POST /api/v1/tv/sync` (SPEC-0020).
 * @typedef {'idle' | 'loading' | 'playing' | 'paused' | 'ended' | 'failed'} State
 * @typedef {{ playing: string | null, state: State, position: number, played: number,
 *   failure: PlayerFailure | 'stalled' | null, problem: Problem | null }} SyncBody
 *
 * @typedef {{ requestId: string, provider: string, externalId: string, title: string, artist: string, kind: string,
 *   comanda: number | null, startAt: number }} CurrentSong
 * @typedef {{ title: string, artist: string, comanda: number | null, score: number }} NextSong
 * @typedef {{ provider: string, externalId: string, title: string, artist: string }} ReserveSong
 * @typedef {{ venue: string, now: CurrentSong | null, next: NextSong[], paused: boolean, accepting: boolean, retryIn: number | null,
 *   code: string, address: string, qrUrl: string, reserve: ReserveSong[], version: string }} Answer
 */

/**
 * @typedef {{ title: string, artist: string, kind: string | null, comanda: number | null }} ViewSong
 * @typedef {{ screen: 'song' | 'empty' | 'waiting', notice: Problem | 'offline' | 'paused' | 'retry' | null, retryIn: number | null,
 *   venue: string | null, song: ViewSong | null, next: NextSong[], invite: 'open' | 'closed' | 'askStaff' | null,
 *   code: string | null, address: string | null, qrUrl: string | null }} View
 *
 * @typedef {{ do: 'load', videoId: string, startAt: number }
 *   | { do: 'play' } | { do: 'pause' } | { do: 'stop' }
 *   | { do: 'sync', body: SyncBody }
 *   | { do: 'retryPlayer' } | { do: 'reloadPage' }
 *   | { do: 'show', view: View }} Command
 */

/**
 * Um vídeo carregado, da fila ou da reserva.
 * @typedef {object} Video
 * @property {string} videoId
 * @property {number} startAt
 * @property {Exclude<State, 'idle'>} state
 * @property {SyncBody['failure']} failure
 * @property {number} position
 * @property {number} played quanto a posição avançou, sem os saltos
 * @property {number} stillFor o vigia: há quanto tempo a posição não avança
 * @property {boolean} gaveSign se o player disse algo dele, além do fim, desde o último `load`
 * @property {boolean} hadError se já deu erro `broken`
 * @property {number} reloadsBeforeStart
 * @property {number} reloadsAfterStart
 */

// Tempos em segundos.
const SYNC_EVERY = 2;
const LONGEST_ADVANCE = 2;
const STARTED_AFTER = 1;
const STILL_BEFORE_START = 60;
const STILL_AFTER_START = 20;
const RESERVE_AFTER = 10;
const RETRY_PROBLEM_EVERY = 60;
const ASK_STAFF_AFTER = 15 * 60;
const LAST_POSITION = 86_400;

const RELOADS_BEFORE_START = 1;
const RELOADS_AFTER_START = 2;
const SILENCES_TO_BE_DOWN = 2;

export class TvCore {
  /** @type {Command[]} */
  #commands = [];
  #at = 0;
  #isReloadingPage = false;

  // A chamada
  #isCalling = false;
  /** @type {number | null} */
  #calledAt = null;
  /** @type {SyncBody | null} */
  #told = null;
  #silences = 0;

  // A última resposta
  /** @type {Answer | null} */
  #answer = null;
  #answeredAt = 0;
  /** @type {string | null} */
  #version = null;

  // O player
  /** @type {string | null} */
  #lastLoaded = null;
  /**
   * A música de `now`. Continua aqui depois de acabar, até a resposta dizer o que vem.
   * @type {(Video & { requestId: string }) | null}
   */
  #song = null;
  /**
   * A música da casa que toca com o Juker fora.
   * @type {(Video & { title: string, artist: string }) | null}
   */
  #reserve = null;
  #reserveTurn = 0;
  #nothingSince = 0;

  /** @type {Problem | null} */
  #problem = null;
  #problemTriedAt = 0;

  #shown = '';

  /**
   * Conta o que aconteceu e recebe o que fazer, em ordem.
   * @param {TvEvent} event
   * @returns {Command[]}
   */
  step(event) {
    this.#commands = [];
    if (this.#isReloadingPage) {
      return this.#commands;
    }

    this.#passTime(event.at);
    this.#hear(event);
    if (this.#isReloadingPage) {
      return this.#commands;
    }

    this.#checkWatchdog();
    this.#startReserve();
    this.#retryProblem();
    if (!this.#isReloadingPage) {
      this.#sync();
      this.#show();
    }

    return this.#commands;
  }

  /** @param {number} at */
  #passTime(at) {
    const video = this.#video;
    if (video !== null && !this.#isWatchdogStopped) {
      video.stillFor += at - this.#at;
    }

    this.#at = at;
  }

  /** @param {TvEvent} event */
  #hear(event) {
    switch (event.type) {
      case 'answer': return this.#hearAnswer(event.body);
      case 'silence': return this.#hearSilence();
      case 'player': return this.#hearPlayer(event);
      case 'error': return this.#hearError(event);
      case 'problem': return this.#setProblem(event.problem);
    }
  }

  // --- A chamada ---

  #sync() {
    const body = this.#body();
    if (this.#isCalling || !(this.#isSyncDue || this.#hasNews(body))) {
      return;
    }

    this.#isCalling = true;
    this.#calledAt = this.#at;
    this.#told = body;
    this.#commands.push({ do: 'sync', body });
  }

  get #isSyncDue() {
    return this.#calledAt === null || this.#at - this.#calledAt >= SYNC_EVERY;
  }

  /**
   * Fim, falha ou problema que a última chamada não contou. Se ela ficou sem resposta, o aviso se repete no passo de sempre,
   * e não na hora: um Juker que recusa tudo não pode virar chamada sem parar.
   * @param {SyncBody} body
   */
  #hasNews(body) {
    const told = this.#told;
    const isOver = body.state === 'ended' || body.state === 'failed';
    return body.problem !== (told?.problem ?? null)
      || (isOver && (body.playing !== told?.playing || body.state !== told.state));
  }

  /** @returns {SyncBody} Sempre sobre a música da fila, mesmo com a reserva tocando. */
  #body() {
    const song = this.#song;
    return {
      playing: song?.requestId ?? null,
      state: song?.state ?? 'idle',
      position: song?.position ?? 0,
      played: song?.played ?? 0,
      failure: song?.failure ?? null,
      problem: this.#problem,
    };
  }

  // --- A resposta ---

  /** @param {Answer} answer */
  #hearAnswer(answer) {
    // Antes de ler a resposta: se ela vier num formato que ninguém espera, a TV continua chamando.
    this.#isCalling = false;
    this.#silences = 0;

    const now = answer?.now ?? null;
    const version = answer?.version ?? null;
    const isSame = now !== null && this.#reserve === null && now.requestId === this.#song?.requestId;

    this.#version ??= version;
    if (version !== this.#version && !(isSame && isActive(this.#song))) {
      this.#reloadPage();
      return;
    }

    this.#answer = answer;
    this.#answeredAt = this.#at;

    if (now === null) {
      this.#stop();
    } else if (!isSame) {
      this.#loadSong(now);
    } else if (answer.paused && this.#song?.state === 'playing') {
      this.#commands.push({ do: 'pause' });
    }

    this.#undoRemotePause();
  }

  /** @param {CurrentSong} now */
  #loadSong(now) {
    this.#reserve = null;
    this.#song = { ...newVideo(now.externalId, now.startAt), requestId: now.requestId };
    this.#load(this.#song);
  }

  #stop() {
    if (this.#video === null) {
      return;
    }

    this.#song = null;
    this.#reserve = null;
    this.#nothingSince = this.#at;
    this.#commands.push({ do: 'stop' });
  }

  #reloadPage() {
    this.#isReloadingPage = true;
    this.#commands.push({ do: 'reloadPage' });
  }

  #hearSilence() {
    this.#isCalling = false;
    this.#silences++;
    this.#undoRemotePause();
  }

  /** Quem pausa é o painel do bar. A pausa do controle remoto da TV dura só até acabar uma chamada. */
  #undoRemotePause() {
    if (this.#video?.state === 'paused' && !this.#isBarPaused && this.#problem === null) {
      this.#commands.push({ do: 'play' });
    }
  }

  // --- O player ---

  /** @param {PlayerEvent} event */
  #hearPlayer({ videoId, status, position }) {
    if (videoId !== this.#lastLoaded) {
      return;
    }

    if (status === 'playing') {
      this.#setProblem(null);
    }

    const video = this.#video;
    if (!isActive(video)) {
      return;
    }

    if (status === 'ended') {
      // O player repete o fim do vídeo anterior já com o endereço do novo.
      if (video.gaveSign) {
        this.#end(video);
      }

      return;
    }

    video.gaveSign = true;
    if (status !== 'unstarted') {
      video.state = status;
      move(video, position);
      if (status === 'playing' && this.#isBarPaused) {
        this.#commands.push({ do: 'pause' });
      }
    }
  }

  /** @param {Video} video */
  #end(video) {
    if (video === this.#reserve) {
      this.#loadNextReserve();
      return;
    }

    video.state = 'ended';
    this.#nothingSince = this.#at;
  }

  /** @param {ErrorEvent} event */
  #hearError({ videoId, failure }) {
    const video = this.#video;
    if (videoId !== this.#lastLoaded || !isActive(video)) {
      return;
    }

    const isFirst = !video.hadError;
    video.hadError = true;
    if (failure === 'broken' && isFirst && this.#canReload(video)) {
      this.#reload(video);
    } else {
      this.#fail(video, failure);
    }
  }

  /**
   * @param {Video} video
   * @param {PlayerFailure | 'stalled'} failure
   */
  #fail(video, failure) {
    video.state = 'failed';
    video.failure = failure;
    this.#nothingSince = this.#at;
  }

  // --- O vigia ---

  #checkWatchdog() {
    const video = this.#video;
    if (!isActive(video)) {
      return;
    }

    if (video === this.#reserve) {
      if (video.stillFor >= STILL_BEFORE_START) {
        this.#loadNextReserve();
      }
    } else if (video.stillFor >= (hasStarted(video) ? STILL_AFTER_START : STILL_BEFORE_START)) {
      if (this.#canReload(video)) {
        this.#reload(video);
      } else {
        this.#fail(video, 'stalled');
      }
    }
  }

  /** A reserva só toca com o Juker fora: para ela, isso não para o vigia. */
  get #isWatchdogStopped() {
    return this.#problem !== null || (this.#reserve === null && (this.#isJukerDown || this.#isBarPaused));
  }

  /** @param {Video} video A da reserva nunca recarrega: dá a vez à próxima. */
  #canReload(video) {
    return video !== this.#reserve
      && (hasStarted(video) ? video.reloadsAfterStart < RELOADS_AFTER_START : video.reloadsBeforeStart < RELOADS_BEFORE_START);
  }

  /** @param {Video} video */
  #reload(video) {
    if (hasStarted(video)) {
      video.reloadsAfterStart++;
    } else {
      video.reloadsBeforeStart++;
      video.position = video.startAt;
    }

    this.#load(video);
  }

  /** @param {Video} video */
  #load(video) {
    video.state = 'loading';
    video.stillFor = 0;
    video.gaveSign = false;
    this.#lastLoaded = video.videoId;
    this.#commands.push({ do: 'load', videoId: video.videoId, startAt: video.position });
  }

  // --- A reserva ---

  /** Vale para a primeira, depois da música da fila, e para a seguinte a uma que deu erro. */
  #startReserve() {
    if (this.#isJukerDown && !isActive(this.#video) && !this.#isBarPaused && this.#problem === null
      && this.#at - this.#nothingSince >= RESERVE_AFTER) {
      this.#loadNextReserve();
    }
  }

  #loadNextReserve() {
    const songs = this.#answer?.reserve ?? [];
    if (songs.length === 0) {
      return;
    }

    const { externalId, title, artist } = songs[this.#reserveTurn % songs.length];
    this.#reserveTurn++;
    this.#reserve = { ...newVideo(externalId, 0), title, artist };
    this.#load(this.#reserve);
  }

  // --- O problema ---

  /** @param {Problem | null} problem */
  #setProblem(problem) {
    if (problem !== this.#problem) {
      this.#problem = problem;
      this.#problemTriedAt = this.#at;
    }
  }

  #retryProblem() {
    if (this.#problem === null || this.#at - this.#problemTriedAt < RETRY_PROBLEM_EVERY) {
      return;
    }

    this.#problemTriedAt = this.#at;
    if (this.#problem === 'playerNotReady' && !this.#isJukerDown) {
      this.#reloadPage();
    } else {
      // Com o Juker fora, recarregar deixaria a TV numa página de erro.
      this.#commands.push({ do: 'retryPlayer' });
    }
  }

  // --- A tela ---

  #show() {
    const view = this.#view();
    const text = JSON.stringify(view);
    if (text !== this.#shown) {
      this.#shown = text;
      this.#commands.push({ do: 'show', view });
    }
  }

  /** @returns {View} */
  #view() {
    const answer = this.#answer;
    const notice = this.#notice();
    return {
      screen: this.#screen(),
      notice,
      retryIn: notice === 'retry' ? this.#retryIn() : null,
      venue: answer?.venue ?? null,
      song: this.#viewSong(),
      next: answer?.next ?? [],
      invite: this.#invite(),
      code: answer?.code ?? null,
      address: answer?.address ?? null,
      qrUrl: answer?.qrUrl ?? null,
    };
  }

  /** @returns {View['screen']} */
  #screen() {
    if (this.#video !== null) {
      return 'song';
    }

    return this.#answer === null || this.#isBrakeWaiting || this.#problem !== null ? 'waiting' : 'empty';
  }

  /** @returns {View['notice']} */
  #notice() {
    if (this.#problem !== null) {
      return this.#problem;
    }

    if (this.#isJukerDown) {
      return 'offline';
    }

    if (this.#isBarPaused) {
      return 'paused';
    }

    return this.#isBrakeWaiting ? 'retry' : null;
  }

  #retryIn() {
    const left = (this.#answer?.retryIn ?? 0) - (this.#at - this.#answeredAt);
    return Math.max(1, Math.ceil(left));
  }

  /** @returns {ViewSong | null} */
  #viewSong() {
    if (this.#reserve !== null) {
      return { title: this.#reserve.title, artist: this.#reserve.artist, kind: null, comanda: null };
    }

    const now = this.#answer?.now ?? null;
    return now && { title: now.title, artist: now.artist, kind: now.kind, comanda: now.comanda };
  }

  /** @returns {View['invite']} */
  #invite() {
    if (this.#answer === null) {
      return null;
    }

    if (!this.#answer.accepting) {
      return 'closed';
    }

    return this.#at - this.#answeredAt >= ASK_STAFF_AFTER ? 'askStaff' : 'open';
  }

  // --- A situação ---

  /** O vídeo que está no player, mesmo que já tenha acabado ou falhado. */
  get #video() {
    return this.#reserve ?? this.#song;
  }

  get #isJukerDown() {
    return this.#silences >= SILENCES_TO_BE_DOWN;
  }

  get #isBarPaused() {
    return this.#answer?.paused ?? false;
  }

  /** O freio do servidor: depois de três falhas, ele espera antes de mandar outra música. */
  get #isBrakeWaiting() {
    return (this.#answer?.retryIn ?? null) !== null;
  }
}

/**
 * @param {string} videoId
 * @param {number} startAt
 * @returns {Video}
 */
function newVideo(videoId, startAt) {
  return {
    videoId,
    startAt,
    state: 'loading',
    failure: null,
    position: startAt,
    played: 0,
    stillFor: 0,
    gaveSign: false,
    hadError: false,
    reloadsBeforeStart: 0,
    reloadsAfterStart: 0,
  };
}

/**
 * @template {Video} T
 * @param {T | null} video
 * @returns {video is T}
 */
function isActive(video) {
  return video !== null && (video.state === 'loading' || video.state === 'playing' || video.state === 'paused');
}

/** @param {Video} video */
function hasStarted(video) {
  return video.played >= STARTED_AFTER;
}

/**
 * Guarda a posição nova. Salto não conta como tocado: pode ser a posição do vídeo anterior.
 * @param {Video} video
 * @param {number} position
 */
function move(video, position) {
  // Fora da faixa, a rota recusaria a batida inteira, e a TV acharia que o Juker caiu. O isFinite vem antes porque a
  // comparação sozinha converte: null viraria 0, e o texto '1.5' passaria por número.
  if (!Number.isFinite(position) || position < 0 || position > LAST_POSITION) {
    return;
  }

  const advance = position - video.position;
  video.position = position;
  if (advance > 0 && advance <= LONGEST_ADVANCE) {
    video.played += advance;
    video.stillFor = 0;
  }
}
