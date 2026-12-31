import type { StatusReason } from 'Episode/Status/getEpisodeStatus';
import translate from 'Utilities/String/translate';
import {
  DownloadMatchFile,
  DownloadMatchState,
  EpisodeDownloadMatch,
} from './useDownloadMatch';

// What is known about the downloads folder as a whole, undefined until loaded
export interface DownloadCheck {
  checkedAt?: string;
  isPartial: boolean;
  isUnavailable: boolean;
}

const LABELS: Record<DownloadMatchState, () => string> = {
  ready: () => translate('DownloadMatchReasonReady'),
  possible: () => translate('DownloadMatchReasonPossible'),
  blocked: () => translate('DownloadMatchReasonBlocked'),
  inProgress: () => translate('DownloadMatchReasonInProgress'),
  inLibrary: () => translate('DownloadMatchReasonInLibrary'),
  notFound: () => translate('DownloadMatchReasonNotFound'),
};

function getFileMessages(state: DownloadMatchState, file: DownloadMatchFile) {
  switch (state) {
    case 'inLibrary':
      return [
        translate('DownloadMatchReasonInLibraryAs', {
          path: file.libraryPath ?? '',
        }),
      ];
    case 'inProgress':
      return [translate('DownloadMatchReasonInProgressMessage')];
    case 'blocked':
      return file.rejections;
    default:
      return [...(file.evidence ? [file.evidence] : []), ...file.cautions];
  }
}

// Only says something was not found when it was looked for, and otherwise why it wasn't
export default function getDownloadMatchReason(
  episodeId: number,
  match: EpisodeDownloadMatch | undefined,
  check: DownloadCheck | undefined,
  isGrabbed: boolean
): StatusReason | undefined {
  const key = `download-${episodeId}`;

  if (!check) {
    return undefined;
  }

  if (!match) {
    // Every row would say the same, it matters most for what was downloaded before
    return isGrabbed
      ? {
          key,
          label: '',
          messages: [
            {
              title: '',
              messages: [
                check.isUnavailable
                  ? translate('DownloadMatchReasonCannotCheck')
                  : translate('DownloadMatchReasonNotChecked'),
              ],
            },
          ],
          isProblem: false,
          canCheckDownloads: !check.isUnavailable,
        }
      : undefined;
  }

  const { state, files, message } = match;
  const hasSeveral = files.length > 1;

  return {
    key,
    label:
      state === 'notFound' && check.isPartial
        ? translate('DownloadMatchReasonNotFoundPartial')
        : LABELS[state](),
    subject: files.length === 1 ? files[0].path : undefined,
    date: check.checkedAt,
    messages: [
      ...(message ? [{ title: '', messages: [message] }] : []),
      ...files.map((file) => ({
        title: hasSeveral ? file.path : '',
        messages: getFileMessages(state, file),
      })),
    ],
    isProblem: false,
    isDownloadKnown: state !== 'notFound' || !!message,
    isImportable: state === 'ready',
    importEpisodeId:
      files.length && ['ready', 'possible', 'blocked'].includes(state)
        ? episodeId
        : undefined,
  };
}
