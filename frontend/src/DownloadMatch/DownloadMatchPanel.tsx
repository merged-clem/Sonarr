import React, { ReactNode, useCallback, useState } from 'react';
import {
  setDownloadCleanupOptions,
  useDownloadCleanupOptions,
} from 'Activity/DownloadCleanup/downloadCleanupOptionsStore';
import CommandNames from 'Commands/CommandNames';
import { useExecuteCommand } from 'Commands/useCommands';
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
  useDownloadMatchStatus,
  useDownloadsFolder,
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

function ScanResult({ scan }: { scan: DownloadMatchScan }) {
  const { shortDateFormat, timeFormat } = useUiSettingsValues();
  const { readyCount, possibleCount, problems } = scan;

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
        {translate('DownloadMatchCheckedAt', {
          path: scan.downloadsFolder,
          date: formatDateTime(scan.scannedAt, shortDateFormat, timeFormat),
          count: scan.episodeCount,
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
  onFilterPress: (states: DownloadMatchState[]) => void;
}

function DownloadMatchPanel({ onFilterPress }: DownloadMatchPanelProps) {
  const { data } = useDownloadMatchStatus();
  const isChecking = useIsCheckingDownloads();
  const { downloadsFolder: chosenFolder } = useDownloadCleanupOptions();
  const executeCommand = useExecuteCommand();
  const [isChangingFolder, setIsChangingFolder] = useState(false);

  const scan = data?.scan;
  const { data: folder } = useDownloadsFolder(!!data && !scan && !isChecking);

  const check = useCallback(
    (downloadsFolder?: string) =>
      executeCommand({
        name: CommandNames.FindDownloadedEpisodes,
        downloadsFolder,
      }),
    [executeCommand]
  );

  const handleCheckPress = useCallback(
    () => check(chosenFolder),
    [check, chosenFolder]
  );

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
    () => onFilterPress(['ready']),
    [onFilterPress]
  );

  const handleShowPossiblePress = useCallback(
    () => onFilterPress(['possible']),
    [onFilterPress]
  );

  if (!data || (!scan && !folder && !isChecking)) {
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
  const readyCount = scan?.readyCount ?? 0;
  const possibleCount = scan?.possibleCount ?? 0;
  const importCount = readyCount + possibleCount;

  let kind: 'info' | 'success' | 'warning' = kinds.INFO;
  let content: ReactNode = folder?.path
    ? translate('DownloadMatchIntro', { path: folder.path })
    : translate('DownloadMatchIntroNoPath');

  if (scan) {
    kind = readyCount ? kinds.SUCCESS : kinds.INFO;
    content = <ScanResult scan={scan} />;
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
            folder={scan?.downloadsFolder ?? folder?.path ?? chosenFolder ?? ''}
            onSubmit={handleFolderSubmit}
          />
        ) : null}
      </div>

      <div className={styles.buttons}>
        {importCount ? (
          <ReviewDownloadMatchesButton kind={kinds.PRIMARY}>
            {importCount === 1
              ? translate('DownloadMatchReviewOne')
              : translate('DownloadMatchReview', { count: importCount })}
          </ReviewDownloadMatchesButton>
        ) : null}

        {readyCount ? (
          <Button size={sizes.SMALL} onPress={handleShowReadyPress}>
            {translate('DownloadMatchShowReady')}
          </Button>
        ) : null}

        {possibleCount ? (
          <Button size={sizes.SMALL} onPress={handleShowPossiblePress}>
            {translate('DownloadMatchShowPossible')}
          </Button>
        ) : null}

        <Button
          kind={scan || problem ? kinds.DEFAULT : kinds.PRIMARY}
          size={sizes.SMALL}
          onPress={handleCheckPress}
        >
          {scan || problem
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
