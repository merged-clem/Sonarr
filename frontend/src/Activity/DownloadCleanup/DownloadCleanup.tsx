import classNames from 'classnames';
import React, { useCallback, useMemo, useState } from 'react';
import CommandNames from 'Commands/CommandNames';
import { useExecuteCommand } from 'Commands/useCommands';
import Alert from 'Components/Alert';
import TextInput from 'Components/Form/TextInput';
import Link from 'Components/Link/Link';
import LoadingIndicator from 'Components/Loading/LoadingIndicator';
import PageContent from 'Components/Page/PageContent';
import PageContentBody from 'Components/Page/PageContentBody';
import PageHeading from 'Components/Page/PageHeading';
import PageMessage from 'Components/Page/PageMessage';
import PageToolbar from 'Components/Page/Toolbar/PageToolbar';
import ToolbarItem from 'Components/Page/Toolbar/ToolbarItem';
import ProgressBar from 'Components/ProgressBar';
import Column from 'Components/Table/Column';
import Table from 'Components/Table/Table';
import TableBody from 'Components/Table/TableBody';
import { icons, kinds } from 'Helpers/Props';
import { SortDirection } from 'Helpers/Props/sortDirections';
import InteractiveImportModal from 'InteractiveImport/InteractiveImportModal';
import { useUiSettingsValues } from 'Settings/UI/useUiSettings';
import { CheckInputChanged, InputChanged } from 'typings/inputs';
import { SelectStateInputProps } from 'typings/props';
import formatDateTime from 'Utilities/Date/formatDateTime';
import formatBytes from 'Utilities/Number/formatBytes';
import translate from 'Utilities/String/translate';
import DownloadCleanupConfirmModal from './DownloadCleanupConfirmModal';
import DownloadCleanupFolders from './DownloadCleanupFolders';
import {
  setDownloadCleanupSort,
  useDownloadCleanupOptions,
} from './downloadCleanupOptionsStore';
import DownloadCleanupRow from './DownloadCleanupRow';
import useDownloadCleanup, {
  CleanupDownload,
  CleanupStatus,
  STATUSES,
  useDownloadCleanupDefaults,
} from './useDownloadCleanup';
import styles from './DownloadCleanup.module.css';

type FilterKey = 'all' | 'removable' | CleanupStatus;

const NO_DOWNLOADS: CleanupDownload[] = [];
const NO_FOLDERS: string[] = [];

const COLUMNS: Column[] = [
  {
    name: 'id',
    label: () => translate('Name'),
    isSortable: true,
    isVisible: true,
  },
  {
    name: 'status',
    label: () => translate('Status'),
    isSortable: true,
    isVisible: true,
  },
  {
    name: 'match',
    label: () => translate('DownloadCleanupColumnMatch'),
    isSortable: true,
    isVisible: true,
  },
  {
    name: 'size',
    label: () => translate('Size'),
    isSortable: true,
    isVisible: true,
  },
  {
    name: 'bytesFreed',
    label: () => translate('DownloadCleanupFrees'),
    isSortable: true,
    isVisible: true,
  },
  { name: 'import', label: '', isVisible: true },
];

function getSortValue(download: CleanupDownload, sortKey: string) {
  switch (sortKey) {
    case 'status':
      return STATUSES.findIndex(({ status }) => status === download.status);
    case 'match':
      return download.files.find((file) => file.libraryPath)?.libraryPath ?? '';
    case 'size':
      return download.size;
    case 'bytesFreed':
      return download.canRemove ? download.bytesFreed : -1;
    default:
      return download.id;
  }
}

function sortDownloads(
  downloads: CleanupDownload[],
  sortKey: string,
  sortDirection: SortDirection
) {
  const direction = sortDirection === 'ascending' ? 1 : -1;

  return [...downloads].sort((a, b) => {
    const first = getSortValue(a, sortKey);
    const second = getSortValue(b, sortKey);
    const result =
      typeof first === 'number' && typeof second === 'number'
        ? first - second
        : String(first).localeCompare(String(second), undefined, {
            numeric: true,
          });

    return result * direction || a.id.localeCompare(b.id);
  });
}

function getProgressText(isRemoving: boolean, checked = 0, total = 0) {
  if (isRemoving) {
    return translate('DownloadCleanupProgressRemoving', {
      checked: checked + 1,
      total,
    });
  }

  return total
    ? translate('DownloadCleanupProgressDownloads', {
        checked: checked + 1,
        total,
      })
    : translate('DownloadCleanupProgressLibrary', { checked });
}

function sum(downloads: CleanupDownload[], key: 'size' | 'bytesFreed') {
  return downloads.reduce((total, download) => total + download[key], 0);
}

interface SummaryFilterProps {
  filterKey: FilterKey;
  label: string;
  value: string;
  description: string;
  isActive: boolean;
  onPress: (filterKey: FilterKey) => void;
}

function SummaryFilter({
  filterKey,
  label,
  value,
  description,
  isActive,
  onPress,
}: SummaryFilterProps) {
  const handlePress = useCallback(
    () => onPress(isActive ? 'all' : filterKey),
    [filterKey, isActive, onPress]
  );

  return (
    <Link
      className={classNames(styles.summaryItem, isActive && styles.isActive)}
      aria-pressed={isActive}
      onPress={handlePress}
    >
      <span className={styles.summaryLabel}>{label}</span>
      <span className={styles.summaryValue}>{value}</span>
      <span className={styles.summaryDescription}>{description}</span>
    </Link>
  );
}

function DownloadCleanup() {
  const { data, error, isLoading, isScanExecuting, isRemoveExecuting } =
    useDownloadCleanup();
  const { data: defaults } = useDownloadCleanupDefaults();
  const options = useDownloadCleanupOptions();
  const { sortKey, sortDirection } = options;
  const { shortDateFormat, timeFormat } = useUiSettingsValues();
  const executeCommand = useExecuteCommand();

  const [filterKey, setFilterKey] = useState<FilterKey>('all');
  const [search, setSearch] = useState('');
  const [selected, setSelected] = useState<ReadonlySet<string>>(new Set());
  const [confirmIds, setConfirmIds] = useState<string[]>([]);
  const [isConfirmOpen, setIsConfirmOpen] = useState(false);
  const [importFolder, setImportFolder] = useState<string>();
  const [isImportOpen, setIsImportOpen] = useState(false);

  const scan = data?.scan;
  const downloads = scan?.downloads ?? NO_DOWNLOADS;
  const progress = data?.progress;
  const isExecuting = isScanExecuting || isRemoveExecuting;

  const downloadsFolder =
    options.downloadsFolder ??
    scan?.downloadsFolder ??
    defaults?.downloadsFolder ??
    '';
  const libraryFolders =
    options.libraryFolders ??
    scan?.libraryFolders ??
    defaults?.libraryFolders ??
    NO_FOLDERS;
  const suggestedFolders = [
    ...(defaults?.libraryFolders ?? []),
    ...(defaults?.otherFolders ?? []),
  ];

  const items = useMemo(() => {
    const term = search.trim().toLowerCase();

    return sortDownloads(
      downloads.filter(
        (download) =>
          (filterKey === 'all' ||
            (filterKey === 'removable'
              ? download.canRemove
              : download.status === filterKey)) &&
          download.id.toLowerCase().includes(term)
      ),
      sortKey,
      sortDirection
    );
  }, [downloads, filterKey, search, sortKey, sortDirection]);

  // Rows that are filtered out are never part of the selection
  const removableIds = useMemo(
    () => items.filter((item) => item.canRemove).map((item) => item.id),
    [items]
  );
  const selectedIds = useMemo(
    () => removableIds.filter((id) => selected.has(id)),
    [removableIds, selected]
  );

  const removable = downloads.filter((download) => download.canRemove);

  const handleScanPress = useCallback(() => {
    setSelected(new Set());
    executeCommand({
      name: CommandNames.ScanDownloads,
      downloadsFolder,
      libraryFolders,
    });
  }, [downloadsFolder, libraryFolders, executeCommand]);

  const handleSelectedChange = useCallback(
    ({ id, value }: SelectStateInputProps<string>) => {
      setSelected((current) => {
        if (current.has(id) === !!value) {
          return current;
        }

        const next = new Set(current);

        if (value) {
          next.add(id);
        } else {
          next.delete(id);
        }

        return next;
      });
    },
    []
  );

  const handleSelectAllChange = useCallback(
    ({ value }: CheckInputChanged) =>
      setSelected(new Set(value ? removableIds : [])),
    [removableIds]
  );

  const handleSearchChange = useCallback(
    ({ value }: InputChanged<string>) => setSearch(value),
    []
  );

  const handleSortPress = useCallback(
    (key: string, direction?: SortDirection) =>
      setDownloadCleanupSort({ sortKey: key, sortDirection: direction }),
    []
  );

  const handleRemovePress = useCallback(() => {
    setConfirmIds(selectedIds);
    setIsConfirmOpen(true);
  }, [selectedIds]);

  const handleConfirmClose = useCallback(() => setIsConfirmOpen(false), []);

  const handleConfirm = useCallback(
    (downloadIds: string[]) => {
      setIsConfirmOpen(false);
      setSelected(new Set());
      executeCommand({
        name: CommandNames.RemoveDownloads,
        scanId: scan?.id,
        downloadIds,
      });
    },
    [scan?.id, executeCommand]
  );

  const handleManualImportPress = useCallback((path: string) => {
    setImportFolder(path);
    setIsImportOpen(true);
  }, []);

  const handleManualImportClose = useCallback(() => setIsImportOpen(false), []);

  const removed = data?.lastRemoval?.filter((result) => result.isRemoved) ?? [];

  return (
    <PageContent title={translate('DownloadCleanup')}>
      <PageToolbar>
        <ToolbarItem
          id="scan"
          priority={1}
          groupId="left"
          label={translate('DownloadCleanupScan')}
          iconName={icons.REFRESH}
          isSpinning={isScanExecuting}
          isDisabled={isExecuting || !downloadsFolder || !libraryFolders.length}
          onPress={handleScanPress}
        />

        <ToolbarItem
          id="remove"
          priority={1}
          groupId="left"
          label={translate('DownloadCleanupRemoveSelected')}
          iconName={icons.DELETE}
          isSpinning={isRemoveExecuting}
          isDisabled={isExecuting || !selectedIds.length}
          onPress={handleRemovePress}
        />
      </PageToolbar>

      <PageContentBody>
        <PageHeading
          scope={translate('Activity')}
          title={translate('DownloadCleanup')}
          subtitle={translate('DownloadCleanupSubtitle')}
        />

        <DownloadCleanupFolders
          downloadsFolder={downloadsFolder}
          libraryFolders={libraryFolders}
          suggestedFolders={suggestedFolders}
        />

        {isLoading ? <LoadingIndicator /> : null}

        {error ? (
          <Alert kind={kinds.DANGER}>
            {translate('DownloadCleanupLoadError')}
          </Alert>
        ) : null}

        {isExecuting ? (
          <div className={styles.progress} role="status">
            <ProgressBar
              progress={
                progress?.total ? (progress.checked / progress.total) * 100 : 0
              }
            />
            <div>
              {getProgressText(
                isRemoveExecuting,
                progress?.checked,
                progress?.total
              )}
            </div>
            <div className={styles.progressPath}>{progress?.path}</div>
          </div>
        ) : null}

        {!isExecuting && data?.error ? (
          <Alert kind={kinds.DANGER}>
            {translate('DownloadCleanupScanError', { message: data.error })}
          </Alert>
        ) : null}

        {!isExecuting && data?.lastRemoval ? (
          <Alert
            kind={
              removed.length === data.lastRemoval.length
                ? kinds.SUCCESS
                : kinds.WARNING
            }
          >
            {translate('DownloadCleanupRemovalSummary', {
              removed: removed.length,
              total: data.lastRemoval.length,
              size: formatBytes(
                data.lastRemoval.reduce((t, r) => t + r.bytesFreed, 0)
              ),
            })}
            {data.lastRemoval
              .filter((result) => result.problem)
              .map(({ id, problem }) => (
                <div key={id}>
                  <strong>{id}</strong>: {problem?.message}
                </div>
              ))}
          </Alert>
        ) : null}

        {data && !scan && !data.error && !isExecuting ? (
          <PageMessage>{translate('DownloadCleanupNotScanned')}</PageMessage>
        ) : null}

        {scan && !isScanExecuting ? (
          <>
            {scan.isComplete ? null : (
              <Alert kind={kinds.DANGER}>
                {translate('DownloadCleanupScanIncomplete')}
                {scan.problems.map((problem) => (
                  <div key={problem}>{problem}</div>
                ))}
              </Alert>
            )}

            <div className={styles.scanned}>
              {translate('DownloadCleanupScannedAt', {
                date: formatDateTime(
                  scan.scannedAt,
                  shortDateFormat,
                  timeFormat
                ),
                folders: scan.libraryFolders.join(', '),
              })}
            </div>

            {importFolder && !isImportOpen ? (
              <PageMessage>
                {translate('DownloadCleanupAfterImport')}
              </PageMessage>
            ) : null}

            {downloads.length ? (
              <>
                <div className={styles.summary}>
                  <SummaryFilter
                    filterKey="removable"
                    label={translate('DownloadCleanupTotalReclaimable')}
                    value={formatBytes(sum(removable, 'bytesFreed'))}
                    description={translate(
                      'DownloadCleanupTotalReclaimableDescription',
                      { count: removable.length }
                    )}
                    isActive={filterKey === 'removable'}
                    onPress={setFilterKey}
                  />

                  {STATUSES.map(({ status, label, description }) => {
                    const matching = downloads.filter(
                      (download) => download.status === status
                    );

                    return (
                      <SummaryFilter
                        key={status}
                        filterKey={status}
                        label={`${label()} (${formatBytes(
                          sum(matching, 'size')
                        )})`}
                        value={String(matching.length)}
                        description={description()}
                        isActive={filterKey === status}
                        onPress={setFilterKey}
                      />
                    );
                  })}
                </div>

                <TextInput
                  className={styles.search}
                  name="search"
                  value={search}
                  placeholder={translate('DownloadCleanupSearch')}
                  onChange={handleSearchChange}
                />

                {items.length ? (
                  <Table
                    selectAll={true}
                    allSelected={
                      !!removableIds.length &&
                      selectedIds.length === removableIds.length
                    }
                    allUnselected={!selectedIds.length}
                    columns={COLUMNS}
                    sortKey={sortKey}
                    sortDirection={sortDirection}
                    onSelectAllChange={handleSelectAllChange}
                    onSortPress={handleSortPress}
                  >
                    <TableBody>
                      {items.map((download) => (
                        <DownloadCleanupRow
                          key={download.id}
                          download={download}
                          isSelected={selected.has(download.id)}
                          onSelectedChange={handleSelectedChange}
                          onManualImportPress={handleManualImportPress}
                        />
                      ))}
                    </TableBody>
                  </Table>
                ) : (
                  <PageMessage>
                    {translate('DownloadCleanupFilterEmpty')}
                  </PageMessage>
                )}
              </>
            ) : (
              <PageMessage>
                {translate('DownloadCleanupEmpty', {
                  path: scan.downloadsFolder,
                })}
              </PageMessage>
            )}

            <DownloadCleanupConfirmModal
              isOpen={isConfirmOpen}
              scanId={scan.id}
              downloadIds={confirmIds}
              onConfirm={handleConfirm}
              onModalClose={handleConfirmClose}
            />
          </>
        ) : null}

        <InteractiveImportModal
          isOpen={isImportOpen}
          folder={importFolder}
          onModalClose={handleManualImportClose}
        />
      </PageContentBody>
    </PageContent>
  );
}

export default DownloadCleanup;
