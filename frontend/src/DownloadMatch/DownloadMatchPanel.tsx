import React, { ReactNode, useCallback, useMemo, useState } from 'react';
import {
  setDownloadCleanupOptions,
  useDownloadCleanupOptions,
} from 'Activity/DownloadCleanup/downloadCleanupOptionsStore';
import Alert from 'Components/Alert';
import PathInput from 'Components/Form/PathInput';
import Button from 'Components/Link/Button';
import Link from 'Components/Link/Link';
import ProgressBar from 'Components/ProgressBar';
import { kinds, sizes } from 'Helpers/Props';
import { useUiSettingsValues } from 'Settings/UI/useUiSettings';
import { InputChanged } from 'typings/inputs';
import formatDateTime from 'Utilities/Date/formatDateTime';
import translate from 'Utilities/String/translate';
import ReviewDownloadMatchesButton from './ReviewDownloadMatchesButton';
import {
  DownloadMatchScan,
  DownloadMatchState,
  DownloadsFolderStatus,
  useCheckDownloads,
  useDownloadMatchStatus,
  useDownloadsFolder,
  useEpisodeDownloadMatches,
  useIsCheckingDownloads,
} from './useDownloadMatch';
import styles from './DownloadMatchPanel.module.css';

interface FolderFormProps {
  folder: string;
  onSubmit: (folder: string) => void;
}

function FolderForm({ folder, onSubmit }: FolderFormProps) {
  const [value, setValue] = useState(folder);

  const handleChange = useCallback(
    ({ value: newValue }: InputChanged<string>) => setValue(newValue),
    []
  );

  const handlePress = useCallback(
    () => onSubmit(value.trim()),
    [value, onSubmit]
  );

  return (
    <div className={styles.folder}>
      <div className={styles.folderInput}>
        <PathInput
          name="downloadMatchFolder"
          value={value}
          includeFiles={false}
          onChange={handleChange}
        />
      </div>
      <Button isDisabled={!value.trim()} onPress={handlePress}>
        {translate('DownloadMatchUseFolder')}
      </Button>
    </div>
  );
}

function FolderProblem({ problem, message }: DownloadsFolderStatus) {
  return (
    <>
      <strong>{translate('DownloadMatchUnavailable')}</strong>
      <div>{message}</div>

      {problem === 'notReadable' || problem === 'empty' ? (
        <ol className={styles.steps}>
          <li>{translate('DownloadMatchSetupMount')}</li>
          <li>{translate('DownloadMatchSetupMapping')}</li>
          <li>{translate('DownloadMatchSetupCheck')}</li>
        </ol>
      ) : null}

      {problem === 'other' ? null : (
        <Link to="/settings/downloadclients">
          {translate('DownloadClientSettings')}
        </Link>
      )}
    </>
  );
}

interface ScanResultProps {
  scan: DownloadMatchScan;
  episodeCount: number;
  readyCount: number;
  possibleCount: number;
}

function ScanResult({
  scan,
  episodeCount,
  readyCount,
  possibleCount,
}: ScanResultProps) {
  const { shortDateFormat, timeFormat } = useUiSettingsValues();
  const { problems } = scan;
  const checkedDate = formatDateTime(
    scan.scannedAt,
    shortDateFormat,
    timeFormat
  );

  return (
    <>
      {readyCount ? (
        <strong>
          {readyCount === 1
            ? translate('DownloadMatchCountReadyOne')
            : translate('DownloadMatchCountReady', { count: readyCount })}
        </strong>
      ) : null}

      {possibleCount ? (
        <div>
          {possibleCount === 1
            ? translate('DownloadMatchCountPossibleOne')
            : translate('DownloadMatchCountPossible', {
                count: possibleCount,
              })}
        </div>
      ) : null}

      <div>
        {episodeCount === 1
          ? translate('DownloadMatchCheckedAtOne', {
              path: scan.downloadsFolder,
              date: checkedDate,
            })
          : translate('DownloadMatchCheckedAt', {
              path: scan.downloadsFolder,
              date: checkedDate,
              count: episodeCount,
            })}{' '}
        {readyCount || possibleCount
          ? null
          : translate('DownloadMatchNoneFound')}
      </div>

      {problems.length ? (
        <div className={styles.problems}>
          {translate('DownloadMatchPartial')}
          <ul className={styles.steps}>
            {problems.map((problem) => (
              <li key={problem}>{problem}</li>
            ))}
          </ul>
        </div>
      ) : null}
    </>
  );
}

interface DownloadMatchPanelProps {
  seriesId?: number;
  onFilterPress?: (states: DownloadMatchState[]) => void;
}

function DownloadMatchPanel({
  seriesId,
  onFilterPress,
}: DownloadMatchPanelProps) {
  const { data } = useDownloadMatchStatus();
  const isChecking = useIsCheckingDownloads();
  const { downloadsFolder: chosenFolder } = useDownloadCleanupOptions();
  const check = useCheckDownloads();
  const [isChangingFolder, setIsChangingFolder] = useState(false);

  const scan = data?.scan;
  const { data: seriesMatches } = useEpisodeDownloadMatches(
    { seriesId: seriesId ?? 0 },
    seriesId !== undefined && !!scan
  );

  const hasScanResult =
    !!scan && (seriesId === undefined || (seriesMatches?.length ?? 0) > 0);
  const { data: folder } = useDownloadsFolder(
    !!data && !hasScanResult && !isChecking
  );

  const reviewEpisodeIds = useMemo(
    () =>
      seriesId === undefined
        ? undefined
        : seriesMatches
            ?.filter(
              (match) => match.state === 'ready' || match.state === 'possible'
            )
            .map((match) => match.episodeId),
    [seriesId, seriesMatches]
  );

  const handleCheckPress = useCallback(() => check(), [check]);

  const handleChangeFolderPress = useCallback(
    () => setIsChangingFolder((isChanging) => !isChanging),
    []
  );

  const handleFolderSubmit = useCallback(
    (downloadsFolder: string) => {
      setDownloadCleanupOptions({ downloadsFolder });
      setIsChangingFolder(false);
      check(downloadsFolder);
    },
    [check]
  );

  const handleShowReadyPress = useCallback(
    () => onFilterPress?.(['ready']),
    [onFilterPress]
  );

  const handleShowPossiblePress = useCallback(
    () => onFilterPress?.(['possible']),
    [onFilterPress]
  );

  if (
    !data ||
    (seriesId !== undefined && scan && !seriesMatches && !isChecking) ||
    (!hasScanResult && !folder && !scan && !isChecking)
  ) {
    return null;
  }

  if (isChecking) {
    const { checked = 0, total = 0, path } = data.progress ?? {};

    return (
      <div className={styles.progress} role="status">
        <ProgressBar progress={total ? (checked / total) * 100 : 0} />
        <div>
          {total
            ? translate('DownloadMatchProgress', {
                checked: checked + 1,
                total,
              })
            : translate('DownloadMatchProgressLibrary', { checked })}
        </div>
        <div className={styles.progressPath}>{path}</div>
      </div>
    );
  }

  const problem = folder?.problem ? folder : data.failure;
  const episodeCount =
    seriesId === undefined
      ? scan?.episodeCount ?? 0
      : seriesMatches?.length ?? 0;
  const readyCount =
    seriesId === undefined
      ? scan?.readyCount ?? 0
      : seriesMatches?.filter((match) => match.state === 'ready').length ?? 0;
  const possibleCount =
    seriesId === undefined
      ? scan?.possibleCount ?? 0
      : seriesMatches?.filter((match) => match.state === 'possible').length ??
        0;
  const importCount = readyCount + possibleCount;
  const folderPath = scan?.downloadsFolder ?? folder?.path;

  let kind: 'info' | 'success' | 'warning' = kinds.INFO;
  let content: ReactNode = folderPath
    ? translate('DownloadMatchIntro', { path: folderPath })
    : translate('DownloadMatchIntroNoPath');

  if (hasScanResult) {
    kind = readyCount ? kinds.SUCCESS : kinds.INFO;
    content = (
      <ScanResult
        scan={scan}
        episodeCount={episodeCount}
        readyCount={readyCount}
        possibleCount={possibleCount}
      />
    );
  } else if (problem) {
    kind = kinds.WARNING;
    content = <FolderProblem {...problem} />;
  }

  return (
    <Alert className={styles.panel} kind={kind}>
      <div className={styles.content}>
        {content}

        {isChangingFolder ? (
          <FolderForm
            folder={folderPath ?? chosenFolder ?? ''}
            onSubmit={handleFolderSubmit}
          />
        ) : null}
      </div>

      <div className={styles.buttons}>
        {importCount ? (
          <ReviewDownloadMatchesButton
            episodeIds={reviewEpisodeIds}
            kind={kinds.PRIMARY}
          >
            {importCount === 1
              ? translate('DownloadMatchReviewOne')
              : translate('DownloadMatchReview', { count: importCount })}
          </ReviewDownloadMatchesButton>
        ) : null}

        {onFilterPress && readyCount ? (
          <Button size={sizes.SMALL} onPress={handleShowReadyPress}>
            {translate('DownloadMatchShowReady')}
          </Button>
        ) : null}

        {onFilterPress && possibleCount ? (
          <Button size={sizes.SMALL} onPress={handleShowPossiblePress}>
            {translate('DownloadMatchShowPossible')}
          </Button>
        ) : null}

        <Button
          kind={hasScanResult || problem ? kinds.DEFAULT : kinds.PRIMARY}
          size={sizes.SMALL}
          onPress={handleCheckPress}
        >
          {hasScanResult || problem
            ? translate('DownloadMatchCheckAgain')
            : translate('DownloadMatchCheckNow')}
        </Button>

        <Button
          size={sizes.SMALL}
          aria-expanded={isChangingFolder}
          onPress={handleChangeFolderPress}
        >
          {translate('DownloadMatchChangeFolder')}
        </Button>
      </div>
    </Alert>
  );
}

export default DownloadMatchPanel;
