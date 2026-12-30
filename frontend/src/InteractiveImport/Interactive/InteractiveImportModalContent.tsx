import classNames from 'classnames';
import { cloneDeep } from 'lodash';
import React, { useCallback, useEffect, useMemo, useState } from 'react';
import { create } from 'zustand';
import { SelectProvider, useSelect } from 'App/Select/SelectContext';
import CommandNames from 'Commands/CommandNames';
import { useExecuteCommand } from 'Commands/useCommands';
import SelectInput, { SelectInputOption } from 'Components/Form/SelectInput';
import Icon from 'Components/Icon';
import Button from 'Components/Link/Button';
import SpinnerButton from 'Components/Link/SpinnerButton';
import LoadingIndicator from 'Components/Loading/LoadingIndicator';
import Menu from 'Components/Menu/Menu';
import MenuButton from 'Components/Menu/MenuButton';
import MenuContent from 'Components/Menu/MenuContent';
import SelectedMenuItem from 'Components/Menu/SelectedMenuItem';
import ConfirmModal from 'Components/Modal/ConfirmModal';
import ModalBody from 'Components/Modal/ModalBody';
import ModalContent from 'Components/Modal/ModalContent';
import ModalFooter from 'Components/Modal/ModalFooter';
import ModalHeader from 'Components/Modal/ModalHeader';
import Column from 'Components/Table/Column';
import Table from 'Components/Table/Table';
import TableBody from 'Components/Table/TableBody';
import DownloadMatchImportDetails from 'DownloadMatch/DownloadMatchImportDetails';
import DownloadMatchImportSummary from 'DownloadMatch/DownloadMatchImportSummary';
import { EpisodeFile } from 'EpisodeFile/EpisodeFile';
import {
  useDeleteEpisodeFiles,
  useUpdateEpisodeFiles,
} from 'EpisodeFile/useEpisodeFiles';
import usePrevious from 'Helpers/Hooks/usePrevious';
import { align, icons, kinds, scrollDirections } from 'Helpers/Props';
import SelectEpisodeModal from 'InteractiveImport/Episode/SelectEpisodeModal';
import { SelectedEpisode } from 'InteractiveImport/Episode/SelectEpisodeModalContent';
import ImportMode from 'InteractiveImport/ImportMode';
import SelectIndexerFlagsModal from 'InteractiveImport/IndexerFlags/SelectIndexerFlagsModal';
import InteractiveImport, {
  InteractiveImportCommandOptions,
} from 'InteractiveImport/InteractiveImport';
import {
  InteractiveImportOptionsStore,
  interactiveImportOptionsStore,
} from 'InteractiveImport/interactiveImportOptionsStore';
import SelectLanguageModal from 'InteractiveImport/Language/SelectLanguageModal';
import SelectQualityModal from 'InteractiveImport/Quality/SelectQualityModal';
import SelectReleaseGroupModal from 'InteractiveImport/ReleaseGroup/SelectReleaseGroupModal';
import ReleaseType from 'InteractiveImport/ReleaseType';
import SelectReleaseTypeModal from 'InteractiveImport/ReleaseType/SelectReleaseTypeModal';
import SelectSeasonModal from 'InteractiveImport/Season/SelectSeasonModal';
import SelectSeriesModal from 'InteractiveImport/Series/SelectSeriesModal';
import useInteractiveImport, {
  useReprocessInteractiveImportItems,
  useUpdateInteractiveImportItem,
  useUpdateInteractiveImportItems,
} from 'InteractiveImport/useInteractiveImport';
import Language from 'Language/Language';
import { QualityModel } from 'Quality/Quality';
import Series from 'Series/Series';
import { SortCallback } from 'typings/callbacks';
import { CheckInputChanged } from 'typings/inputs';
import formatBytes from 'Utilities/Number/formatBytes';
import getErrorMessage from 'Utilities/Object/getErrorMessage';
import hasDifferentItems from 'Utilities/Object/hasDifferentItems';
import translate from 'Utilities/String/translate';
import InteractiveImportRow from './InteractiveImportRow';
import styles from './InteractiveImportModalContent.module.css';

type SelectType =
  | 'select'
  | 'series'
  | 'season'
  | 'episode'
  | 'releaseGroup'
  | 'quality'
  | 'language'
  | 'indexerFlags'
  | 'releaseType';

// TODO: This feels janky to do, but not sure of a better way currently
type OnSelectedChangeCallback = React.ComponentProps<
  typeof InteractiveImportRow
>['onSelectedChange'];

const COLUMNS = [
  {
    name: 'relativePath',
    label: () => translate('RelativePath'),
    isSortable: true,
    isVisible: true,
  },
  {
    name: 'series',
    label: () => translate('SeriesSingular'),
    isSortable: true,
    isVisible: true,
  },
  {
    name: 'season',
    label: () => translate('Season'),
    isVisible: true,
  },
  {
    name: 'episodes',
    label: () => translate('Episodes'),
    isVisible: true,
  },
  {
    name: 'releaseGroup',
    label: () => translate('ReleaseGroup'),
    isVisible: true,
  },
  {
    name: 'quality',
    label: () => translate('Quality'),
    isSortable: true,
    isVisible: true,
  },
  {
    name: 'languages',
    label: () => translate('Languages'),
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
    name: 'releaseType',
    label: () => translate('ReleaseType'),
    isSortable: true,
    isVisible: true,
  },
  {
    name: 'customFormats',
    label: React.createElement(Icon, {
      name: icons.INTERACTIVE,
      title: () => translate('CustomFormatScore'),
    }),
    isSortable: true,
    isVisible: true,
  },
  {
    name: 'indexerFlags',
    label: React.createElement(Icon, {
      name: icons.FLAG,
      title: () => translate('IndexerFlags'),
    }),
    isSortable: true,
    isVisible: true,
  },
  {
    name: 'rejections',
    label: React.createElement(Icon, {
      name: icons.DANGER,
      kind: kinds.DANGER,
      title: () => translate('Rejections'),
    }),
    isSortable: true,
    isVisible: true,
  },
];

const importModeOptions: SelectInputOption[] = [
  {
    key: 'chooseImportMode',
    value: () => translate('ChooseImportMode'),
    disabled: true,
  },
  {
    key: 'move',
    value: () => translate('MoveFiles'),
  },
  {
    key: 'copy',
    value: () => translate('HardlinkCopyFiles'),
  },
];

function isSameEpisodeFile(
  file: InteractiveImport,
  originalFile?: InteractiveImport
) {
  const { series, seasonNumber, episodes } = file;

  if (!originalFile) {
    return false;
  }

  if (!originalFile.series || series?.id !== originalFile.series.id) {
    return false;
  }

  if (seasonNumber !== originalFile.seasonNumber) {
    return false;
  }

  return !hasDifferentItems(originalFile.episodes, episodes);
}

const filterExistingFilesStore = create<boolean>(() => false);

type InteractiveImportTab = 'all' | 'unmatched' | 'unsaved';

function hasEpisodeMatch(item: InteractiveImport) {
  return Boolean(item.episodes && item.episodes.length > 0);
}

function isValidInteractiveImportItem(item: InteractiveImport) {
  return Boolean(
    item.series &&
      item.seasonNumber != null &&
      !Number.isNaN(item.seasonNumber) &&
      item.episodes?.length &&
      item.quality &&
      item.languages
  );
}

export interface InteractiveImportModalContentProps {
  downloadIds?: string[];
  // Shows the files that were found by checking the downloads folder
  isDownloadMatches?: boolean;
  episodeIds?: number[];
  seriesId?: number;
  seasonNumber?: number;
  showSeries?: boolean;
  allowSeriesChange?: boolean;
  showDelete?: boolean;
  showImportMode?: boolean;
  showFilterExistingFiles?: boolean;
  title?: string;
  folder?: string;
  sortKey?: string;
  sortDirection?: string;
  optionsStore?: InteractiveImportOptionsStore;
  modalTitle: string;
  onModalClose(): void;
}

interface InteractiveImportModalContentInnerProps
  extends InteractiveImportModalContentProps {
  items: InteractiveImport[];
  visibleItems: InteractiveImport[];
  originalItems: InteractiveImport[];
  isFetching: boolean;
  isPopulated: boolean;
  error: ReturnType<typeof useInteractiveImport>['error'];
  isManageEpisodes: boolean;
  activeTab: InteractiveImportTab;
  unmatchedCount: number;
  unsavedCount: number;
  onTabChange(tab: InteractiveImportTab): void;
  onPinItems(ids: number[]): void;
}

function InteractiveImportModalContentInner(
  props: InteractiveImportModalContentInnerProps
) {
  const {
    downloadIds,
    isDownloadMatches = false,
    allowSeriesChange = true,
    showSeries = true,
    showFilterExistingFiles = false,
    showDelete = false,
    showImportMode = true,
    title,
    folder,
    optionsStore = interactiveImportOptionsStore,
    modalTitle,
    onModalClose,
    items,
    visibleItems,
    originalItems,
    isFetching,
    isPopulated,
    error,
    isManageEpisodes,
    activeTab,
    unmatchedCount,
    unsavedCount,
    onTabChange,
    onPinItems,
  } = props;

  const filterExistingFiles = filterExistingFilesStore((state) => state);
  const [reprocessingItems, setReprocessingItems] = useState<Set<number>>(
    new Set()
  );

  const { sortKey, sortDirection, importMode } = optionsStore.useOptions();

  const { updateInteractiveImportItem } = useUpdateInteractiveImportItem();
  const { updateInteractiveImportItems } = useUpdateInteractiveImportItems();

  const { reprocessInteractiveImportItems, isReprocessing } =
    useReprocessInteractiveImportItems();

  const wasReprocessing = usePrevious(isReprocessing);

  const { isDeleting, deleteEpisodeFiles, deleteError } =
    useDeleteEpisodeFiles();

  const { updateEpisodeFiles } = useUpdateEpisodeFiles();

  const [selectModalOpen, setSelectModalOpen] = useState<SelectType | null>(
    null
  );
  const [isConfirmDeleteModalOpen, setIsConfirmDeleteModalOpen] =
    useState(false);
  const [interactiveImportErrorMessage, setInteractiveImportErrorMessage] =
    useState<string | null>(null);
  const previousIsDeleting = usePrevious(isDeleting);
  const executeCommand = useExecuteCommand();

  const {
    allSelected,
    allUnselected,
    selectAll,
    unselectAll,
    toggleSelected,
    useSelectedIds,
  } = useSelect<InteractiveImport>();

  const columns: Column[] = useMemo(() => {
    const result: Column[] = cloneDeep(COLUMNS);

    if (!showSeries) {
      const seriesColumn = result.find((c) => c.name === 'series');

      if (seriesColumn) {
        seriesColumn.isVisible = false;
      }
    }

    const showIndexerFlags = items.some((item) => item.indexerFlags);

    if (!showIndexerFlags) {
      const indexerFlagsColumn = result.find((c) => c.name === 'indexerFlags');

      if (indexerFlagsColumn) {
        indexerFlagsColumn.isVisible = false;
      }
    }

    return result;
  }, [showSeries, items]);

  const rawSelectedIds = useSelectedIds();

  const selectedIds = useMemo(() => {
    const visibleItemIds = new Set(visibleItems.map((item) => item.id));

    return rawSelectedIds.filter((id) => visibleItemIds.has(id));
  }, [rawSelectedIds, visibleItems]);

  const hasInvalidSelectedRow = useMemo(() => {
    return visibleItems.some(
      (item) =>
        selectedIds.includes(item.id) && !isValidInteractiveImportItem(item)
    );
  }, [visibleItems, selectedIds]);

  const hasSelectedRowWithoutEpisodeFileId = useMemo(() => {
    return visibleItems.some(
      (item) => selectedIds.includes(item.id) && !item.episodeFileId
    );
  }, [visibleItems, selectedIds]);

  const bulkSelectOptions = useMemo(() => {
    const { seasonSelectDisabled, episodeSelectDisabled } = visibleItems.reduce(
      (acc, item) => {
        if (!selectedIds.includes(item.id)) {
          return acc;
        }

        const lastSelectedSeason = acc.lastSelectedSeason;

        acc.seasonSelectDisabled ||= !item.series;
        acc.episodeSelectDisabled ||=
          item.seasonNumber === undefined ||
          (lastSelectedSeason >= 0 && item.seasonNumber !== lastSelectedSeason);
        acc.lastSelectedSeason = item.seasonNumber ?? -1;

        return acc;
      },
      {
        seasonSelectDisabled: false,
        episodeSelectDisabled: false,
        lastSelectedSeason: -1,
      }
    );

    const options: SelectInputOption[] = [
      {
        key: 'select',
        value: translate('SelectDropdown'),
        disabled: true,
      },
      {
        key: 'season',
        value: translate('SelectSeason'),
        disabled: seasonSelectDisabled,
      },
      {
        key: 'episode',
        value: translate('SelectEpisodes'),
        disabled: episodeSelectDisabled,
      },
      {
        key: 'quality',
        value: translate('SelectQuality'),
      },
      {
        key: 'releaseGroup',
        value: translate('SelectReleaseGroup'),
      },
      {
        key: 'language',
        value: translate('SelectLanguage'),
      },
      {
        key: 'indexerFlags',
        value: translate('SelectIndexerFlags'),
      },
      {
        key: 'releaseType',
        value: translate('SelectReleaseType'),
      },
    ];

    if (allowSeriesChange) {
      options.splice(1, 0, {
        key: 'series',
        value: translate('SelectSeries'),
      });
    }

    return options;
  }, [allowSeriesChange, visibleItems, selectedIds]);

  const { totalDeleteEpisodeFileCount, totalDeleteEpisodeFileSize } =
    useMemo(() => {
      return visibleItems.reduce(
        (acc, item) => {
          if (selectedIds.indexOf(item.id) > -1 && item.episodeFileId) {
            acc.totalDeleteEpisodeFileCount++;
            acc.totalDeleteEpisodeFileSize += item.size;
          }

          return acc;
        },
        {
          totalDeleteEpisodeFileCount: 0,
          totalDeleteEpisodeFileSize: 0,
        }
      );
    }, [visibleItems, selectedIds]);

  useEffect(() => {
    if (!isDeleting && previousIsDeleting && !deleteError) {
      onModalClose();
    }
  }, [previousIsDeleting, isDeleting, deleteError, onModalClose]);

  const handleSelectAllChange = useCallback(
    ({ value }: CheckInputChanged) => {
      if (value) {
        selectAll();
      } else {
        unselectAll();
      }
    },
    [selectAll, unselectAll]
  );

  const handleSelectedChange = useCallback<OnSelectedChangeCallback>(
    ({ id, value, shiftKey = false }) => {
      toggleSelected({
        id,
        isSelected: value,
        shiftKey,
      });
    },
    [toggleSelected]
  );

  const handleDeleteSelectedPress = useCallback(() => {
    setIsConfirmDeleteModalOpen(true);
  }, [setIsConfirmDeleteModalOpen]);

  const handleConfirmDelete = useCallback(() => {
    setIsConfirmDeleteModalOpen(false);

    const episodeFileIds = visibleItems.reduce((acc: number[], item) => {
      if (selectedIds.indexOf(item.id) > -1 && item.episodeFileId) {
        acc.push(item.episodeFileId);
      }

      return acc;
    }, []);

    deleteEpisodeFiles({ episodeFileIds });
  }, [
    visibleItems,
    selectedIds,
    setIsConfirmDeleteModalOpen,
    deleteEpisodeFiles,
  ]);

  const handleConfirmDeleteModalClose = useCallback(() => {
    setIsConfirmDeleteModalOpen(false);
  }, [setIsConfirmDeleteModalOpen]);

  const handleImportSelectedPress = useCallback(() => {
    const finalImportMode =
      downloadIds || !showImportMode ? 'auto' : importMode;

    const existingFiles: Partial<EpisodeFile>[] = [];
    const files: InteractiveImportCommandOptions[] = [];

    if (finalImportMode === 'chooseImportMode') {
      setInteractiveImportErrorMessage(
        translate('InteractiveImportNoImportMode')
      );

      return;
    }

    const seenEpisodeIds = new Set<number>();
    let hasDuplicateEpisodes = false;

    visibleItems.forEach((item) => {
      const isSelected = selectedIds.indexOf(item.id) > -1;

      if (isSelected) {
        const {
          downloadId,
          series,
          seasonNumber,
          episodes,
          releaseGroup,
          quality,
          languages,
          indexerFlags,
          episodeFileId,
          releaseType,
        } = item;

        if (!series) {
          setInteractiveImportErrorMessage(
            translate('InteractiveImportNoSeries')
          );
          return;
        }

        if (isNaN(seasonNumber)) {
          setInteractiveImportErrorMessage(
            translate('InteractiveImportNoSeason')
          );
          return;
        }

        if (!episodes || !episodes.length) {
          setInteractiveImportErrorMessage(
            translate('InteractiveImportNoEpisode')
          );
          return;
        }

        if (!quality) {
          setInteractiveImportErrorMessage(
            translate('InteractiveImportNoQuality')
          );
          return;
        }

        if (!languages) {
          setInteractiveImportErrorMessage(
            translate('InteractiveImportNoLanguage')
          );
          return;
        }

        if (!hasDuplicateEpisodes) {
          for (const episode of episodes) {
            const hasAlreadySeen = seenEpisodeIds.has(episode.id);

            seenEpisodeIds.add(episode.id);

            if (hasAlreadySeen) {
              hasDuplicateEpisodes = true;
              return;
            }
          }
        }

        setInteractiveImportErrorMessage(null);

        if (episodeFileId) {
          const originalItem = originalItems.find((i) => i.id === item.id);

          if (isSameEpisodeFile(item, originalItem)) {
            existingFiles.push({
              id: episodeFileId,
              releaseGroup,
              quality,
              languages,
              indexerFlags,
              releaseType,
            });

            return;
          }
        }

        files.push({
          path: item.path,
          folderName: item.folderName,
          seriesId: series.id,
          episodeIds: episodes.map((e) => e.id),
          releaseGroup,
          quality,
          languages,
          indexerFlags,
          releaseType,
          downloadId,
          episodeFileId,
        });
      }
    });

    if (hasDuplicateEpisodes) {
      setInteractiveImportErrorMessage(
        translate('InteractiveImportDuplicateEpisodes')
      );

      return;
    }

    let shouldClose = false;

    if (existingFiles.length) {
      updateEpisodeFiles(existingFiles);

      shouldClose = true;
    }

    if (files.length) {
      executeCommand({
        name: CommandNames.ManualImport,
        files,
        importMode: finalImportMode,
        priority: 'high',
      });

      shouldClose = true;
    }

    if (shouldClose) {
      onModalClose();
    }
  }, [
    downloadIds,
    showImportMode,
    importMode,
    visibleItems,
    originalItems,
    selectedIds,
    onModalClose,
    executeCommand,
    updateEpisodeFiles,
  ]);

  const handleSetInteractiveImportMode = useCallback(
    ({ importMode }: { importMode: ImportMode }) => {
      optionsStore.setOption('importMode', importMode);
    },
    [optionsStore]
  );

  const handleSortPress = useCallback<SortCallback>(
    (sortKey, sortDirection) => {
      optionsStore.setSort({ sortKey, sortDirection });
    },
    [optionsStore]
  );

  const handleFilterExistingFilesChange = useCallback(
    (value: string | undefined) => {
      const filter = value !== 'all';
      filterExistingFilesStore.setState(filter);
    },
    []
  );

  const handleImportModeChange = useCallback<
    ({ value }: { value: string }) => void
  >(
    ({ value }) => {
      handleSetInteractiveImportMode({ importMode: value as ImportMode });
    },
    [handleSetInteractiveImportMode]
  );

  const handleSelectModalSelect = useCallback<
    ({ value }: { value: string }) => void
  >(
    ({ value }) => {
      setSelectModalOpen(value as SelectType);
    },
    [setSelectModalOpen]
  );

  const handleSelectModalClose = useCallback(() => {
    setSelectModalOpen(null);
  }, [setSelectModalOpen]);

  const handleReprocessItems = useCallback(
    (ids: number[]) => {
      onPinItems(ids);

      setReprocessingItems((prev) => {
        const newSet = new Set(prev);

        ids.forEach((id) => newSet.add(id));

        return newSet;
      });

      reprocessInteractiveImportItems(ids);
    },
    [onPinItems, reprocessInteractiveImportItems]
  );

  const handleSeriesSelect = useCallback(
    (series: Series) => {
      const updates = {
        series,
        seasonNumber: undefined,
        episodes: [],
      };

      updateInteractiveImportItems(selectedIds, updates);

      handleReprocessItems(selectedIds);
      setSelectModalOpen(null);
    },
    [
      selectedIds,
      updateInteractiveImportItems,
      setSelectModalOpen,
      handleReprocessItems,
    ]
  );

  const handleSeasonSelect = useCallback(
    (seasonNumber: number) => {
      const updates = {
        seasonNumber,
        episodes: [],
      };

      updateInteractiveImportItems(selectedIds, updates);
      handleReprocessItems(selectedIds);

      setSelectModalOpen(null);
    },
    [
      selectedIds,
      setSelectModalOpen,
      updateInteractiveImportItems,
      handleReprocessItems,
    ]
  );

  const handleEpisodesSelect = useCallback(
    (selectedEpisodes: SelectedEpisode[]) => {
      selectedEpisodes.forEach(({ id, episodes }) => {
        updateInteractiveImportItem(id, { episodes });
      });

      const selectedIds = selectedEpisodes.map(({ id }) => id);
      handleReprocessItems(selectedIds);
      setSelectModalOpen(null);
    },
    [updateInteractiveImportItem, setSelectModalOpen, handleReprocessItems]
  );

  const handleReleaseGroupSelect = useCallback(
    (releaseGroup: string) => {
      updateInteractiveImportItems(selectedIds, { releaseGroup });

      handleReprocessItems(selectedIds);
      setSelectModalOpen(null);
    },
    [
      selectedIds,
      updateInteractiveImportItems,
      setSelectModalOpen,
      handleReprocessItems,
    ]
  );

  const handleLanguagesSelect = useCallback(
    (newLanguages: Language[]) => {
      updateInteractiveImportItems(selectedIds, { languages: newLanguages });

      handleReprocessItems(selectedIds);
      setSelectModalOpen(null);
    },
    [
      selectedIds,
      updateInteractiveImportItems,
      setSelectModalOpen,
      handleReprocessItems,
    ]
  );

  const handleQualitySelect = useCallback(
    (quality: QualityModel) => {
      updateInteractiveImportItems(selectedIds, { quality });

      handleReprocessItems(selectedIds);
      setSelectModalOpen(null);
    },
    [
      selectedIds,
      updateInteractiveImportItems,
      setSelectModalOpen,
      handleReprocessItems,
    ]
  );

  const handleIndexerFlagsSelect = useCallback(
    (indexerFlags: number) => {
      updateInteractiveImportItems(selectedIds, { indexerFlags });

      handleReprocessItems(selectedIds);
      setSelectModalOpen(null);
    },
    [
      selectedIds,
      updateInteractiveImportItems,
      setSelectModalOpen,
      handleReprocessItems,
    ]
  );

  const handleReleaseTypeSelect = useCallback(
    (releaseType: string) => {
      updateInteractiveImportItems(selectedIds, {
        releaseType: releaseType as ReleaseType,
      });

      handleReprocessItems(selectedIds);
      setSelectModalOpen(null);
    },
    [
      selectedIds,
      updateInteractiveImportItems,
      setSelectModalOpen,
      handleReprocessItems,
    ]
  );

  const selectedItems = useMemo(
    () => visibleItems.filter((item) => selectedIds.includes(item.id)),
    [visibleItems, selectedIds]
  );

  const orderedSelectedIds = visibleItems.reduce((acc: number[], file) => {
    if (selectedIds.includes(file.id)) {
      acc.push(file.id);
    }

    return acc;
  }, []);

  const selectedItem = selectedIds.length
    ? visibleItems.find((file) => file.id === selectedIds[0])
    : null;

  const errorMessage = getErrorMessage(
    error,
    translate('InteractiveImportLoadError')
  );

  const handleTabPress = useCallback(
    (tab: InteractiveImportTab) => {
      if (tab === activeTab) {
        return;
      }

      setInteractiveImportErrorMessage(null);
      onTabChange(tab);
    },
    [activeTab, onTabChange]
  );

  const tabs = useMemo(() => {
    const result: Array<{
      key: InteractiveImportTab;
      label: string;
      count: number;
      countTone?: 'warning' | 'info';
    }> = [
      {
        key: 'all',
        label: translate('AllFiles'),
        count: items.length,
      },
      {
        key: 'unmatched',
        label: translate('InteractiveImportNoMatch'),
        count: unmatchedCount,
        countTone: unmatchedCount > 0 ? 'warning' : undefined,
      },
    ];

    if (isManageEpisodes && (unsavedCount > 0 || activeTab === 'unsaved')) {
      result.push({
        key: 'unsaved',
        label: translate('InteractiveImportUnsavedMatches'),
        count: unsavedCount,
        countTone: unsavedCount > 0 ? 'info' : undefined,
      });
    }

    return result;
  }, [activeTab, isManageEpisodes, items.length, unmatchedCount, unsavedCount]);

  const handleTabClick = useCallback(
    (event: React.MouseEvent<HTMLButtonElement>) => {
      const tab = event.currentTarget.dataset.tab as
        | InteractiveImportTab
        | undefined;

      if (tab) {
        handleTabPress(tab);
      }
    },
    [handleTabPress]
  );

  const handleTabKeyDown = useCallback(
    (event: React.KeyboardEvent<HTMLButtonElement>) => {
      const index = Number(event.currentTarget.dataset.index);

      if (Number.isNaN(index)) {
        return;
      }

      let nextIndex = -1;

      if (event.key === 'ArrowRight') {
        nextIndex = (index + 1) % tabs.length;
      } else if (event.key === 'ArrowLeft') {
        nextIndex = (index - 1 + tabs.length) % tabs.length;
      } else if (event.key === 'Home') {
        nextIndex = 0;
      } else if (event.key === 'End') {
        nextIndex = tabs.length - 1;
      }

      if (nextIndex >= 0) {
        event.preventDefault();
        handleTabPress(tabs[nextIndex].key);

        const nextTabButton = event.currentTarget.parentElement?.children[
          nextIndex
        ] as HTMLButtonElement | undefined;

        nextTabButton?.focus();
      }
    },
    [handleTabPress, tabs]
  );

  const showTabs = isPopulated && !isFetching && !error && items.length > 0;
  const showTabBar = showTabs || showFilterExistingFiles;

  const emptyMessage = useMemo(() => {
    if (!items.length && isDownloadMatches) {
      return translate('DownloadMatchNoItems');
    }

    if (!items.length) {
      return translate('InteractiveImportNoFilesFound');
    }

    if (activeTab === 'unmatched') {
      return translate('InteractiveImportAllFilesMatched');
    }

    if (activeTab === 'unsaved') {
      return translate('InteractiveImportNoUnsavedMatches');
    }

    return translate('InteractiveImportNoFilesFound');
  }, [activeTab, items.length, isDownloadMatches]);

  useEffect(() => {
    if (!isReprocessing && wasReprocessing) {
      setReprocessingItems(new Set());
    }
  }, [isReprocessing, wasReprocessing]);

  return (
    <ModalContent onModalClose={onModalClose}>
      <ModalHeader className={showTabBar ? styles.headerWithTabs : undefined}>
        {modalTitle} - {title || folder}
      </ModalHeader>

      {showTabBar ? (
        <div className={styles.tabBar}>
          {showTabs ? (
            <div className={styles.tabList} role="tablist">
              {tabs.map((tab, index) => {
                const isSelected = tab.key === activeTab;

                return (
                  <button
                    key={tab.key}
                    type="button"
                    role="tab"
                    aria-selected={isSelected}
                    tabIndex={isSelected ? 0 : -1}
                    data-tab={tab.key}
                    data-index={index}
                    className={classNames(
                      styles.tab,
                      isSelected && styles.selectedTab
                    )}
                    onClick={handleTabClick}
                    onKeyDown={handleTabKeyDown}
                  >
                    <span>{tab.label}</span>
                    <span
                      className={classNames(
                        styles.tabCount,
                        tab.countTone === 'warning' && styles.tabCountWarning,
                        tab.countTone === 'info' && styles.tabCountInfo
                      )}
                    >
                      {tab.count}
                    </span>
                  </button>
                );
              })}
            </div>
          ) : (
            <div />
          )}

          {showFilterExistingFiles ? (
            <div className={styles.filterContainer}>
              <Menu alignMenu={align.RIGHT}>
                <MenuButton>
                  <Icon name={icons.FILTER} size={22} />

                  <div className={styles.filterText}>
                    {filterExistingFiles
                      ? translate('UnmappedFilesOnly')
                      : translate('AllFiles')}
                  </div>
                </MenuButton>

                <MenuContent>
                  <SelectedMenuItem
                    name="all"
                    isSelected={!filterExistingFiles}
                    onPress={handleFilterExistingFilesChange}
                  >
                    {translate('AllFiles')}
                  </SelectedMenuItem>

                  <SelectedMenuItem
                    name="new"
                    isSelected={filterExistingFiles}
                    onPress={handleFilterExistingFilesChange}
                  >
                    {translate('UnmappedFilesOnly')}
                  </SelectedMenuItem>
                </MenuContent>
              </Menu>
            </div>
          ) : null}
        </div>
      ) : null}

      <ModalBody scrollDirection={scrollDirections.BOTH}>
        {isFetching ? <LoadingIndicator /> : null}

        {isDownloadMatches && !!items.length && !isFetching ? (
          <DownloadMatchImportSummary
            items={selectedItems}
            importMode={importMode}
          />
        ) : null}

        {error ? <div>{errorMessage}</div> : null}

        {isPopulated && !!visibleItems.length && !isFetching ? (
          <Table
            columns={columns}
            horizontalScroll={true}
            selectAll={true}
            allSelected={allSelected}
            allUnselected={allUnselected}
            sortKey={sortKey}
            sortDirection={sortDirection}
            onSortPress={handleSortPress}
            onSelectAllChange={handleSelectAllChange}
          >
            <TableBody>
              {visibleItems.map((item) => {
                return (
                  <React.Fragment key={item.id}>
                    <InteractiveImportRow
                      {...item}
                      allowSeriesChange={allowSeriesChange}
                      columns={columns}
                      modalTitle={modalTitle}
                      isReprocessing={reprocessingItems.has(item.id)}
                      isPreselected={item.downloadMatch?.isPreselected}
                      onReprocessItems={handleReprocessItems}
                      onSelectedChange={handleSelectedChange}
                    />

                    <DownloadMatchImportDetails
                      item={item}
                      columnCount={
                        columns.filter((column) => column.isVisible).length + 1
                      }
                    />
                  </React.Fragment>
                );
              })}
            </TableBody>
          </Table>
        ) : null}

        {isPopulated && !visibleItems.length && !isFetching && !error ? (
          <div className={items.length ? styles.emptyState : undefined}>
            {emptyMessage}
          </div>
        ) : null}
      </ModalBody>

      <ModalFooter className={styles.footer}>
        <div className={styles.leftButtons}>
          {showDelete ? (
            <SpinnerButton
              className={styles.deleteButton}
              kind={kinds.DANGER}
              isSpinning={isDeleting}
              isDisabled={
                !selectedIds.length || hasSelectedRowWithoutEpisodeFileId
              }
              onPress={handleDeleteSelectedPress}
            >
              {translate('Delete')}
            </SpinnerButton>
          ) : null}

          {!downloadIds && showImportMode ? (
            <SelectInput
              className={styles.importMode}
              name="importMode"
              value={importMode}
              values={importModeOptions}
              onChange={handleImportModeChange}
            />
          ) : null}

          <SelectInput
            className={styles.bulkSelect}
            name="select"
            value="select"
            values={bulkSelectOptions}
            isDisabled={!selectedIds.length}
            onChange={handleSelectModalSelect}
          />
        </div>

        <div className={styles.rightButtons}>
          {interactiveImportErrorMessage ? (
            <span className={styles.errorMessage}>
              {interactiveImportErrorMessage}
            </span>
          ) : null}

          <Button onPress={onModalClose}>Cancel</Button>

          <Button
            kind={kinds.SUCCESS}
            isDisabled={!selectedIds.length || hasInvalidSelectedRow}
            onPress={handleImportSelectedPress}
          >
            {folder ? translate('Apply') : translate('Import')}
          </Button>
        </div>
      </ModalFooter>

      <SelectSeriesModal
        isOpen={selectModalOpen === 'series'}
        modalTitle={modalTitle}
        onSeriesSelect={handleSeriesSelect}
        onModalClose={handleSelectModalClose}
      />

      <SelectSeasonModal
        isOpen={selectModalOpen === 'season'}
        seriesId={selectedItem?.series?.id}
        modalTitle={modalTitle}
        onSeasonSelect={handleSeasonSelect}
        onModalClose={handleSelectModalClose}
      />

      <SelectEpisodeModal
        isOpen={selectModalOpen === 'episode'}
        selectedIds={orderedSelectedIds}
        seriesId={selectedItem?.series?.id}
        seasonNumbers={
          selectedItem?.seasonNumber == null
            ? undefined
            : [selectedItem.seasonNumber]
        }
        isAnime={selectedItem?.series?.seriesType === 'anime'}
        modalTitle={modalTitle}
        onEpisodesSelect={handleEpisodesSelect}
        onModalClose={handleSelectModalClose}
      />

      <SelectReleaseGroupModal
        isOpen={selectModalOpen === 'releaseGroup'}
        releaseGroup=""
        modalTitle={modalTitle}
        onReleaseGroupSelect={handleReleaseGroupSelect}
        onModalClose={handleSelectModalClose}
      />

      <SelectLanguageModal
        isOpen={selectModalOpen === 'language'}
        languageIds={[0]}
        modalTitle={modalTitle}
        onLanguagesSelect={handleLanguagesSelect}
        onModalClose={handleSelectModalClose}
      />

      <SelectQualityModal
        isOpen={selectModalOpen === 'quality'}
        qualityId={0}
        proper={false}
        real={false}
        modalTitle={modalTitle}
        onQualitySelect={handleQualitySelect}
        onModalClose={handleSelectModalClose}
      />

      <SelectIndexerFlagsModal
        isOpen={selectModalOpen === 'indexerFlags'}
        indexerFlags={0}
        modalTitle={modalTitle}
        onIndexerFlagsSelect={handleIndexerFlagsSelect}
        onModalClose={handleSelectModalClose}
      />

      <SelectReleaseTypeModal
        isOpen={selectModalOpen === 'releaseType'}
        releaseType="unknown"
        modalTitle={modalTitle}
        onReleaseTypeSelect={handleReleaseTypeSelect}
        onModalClose={handleSelectModalClose}
      />

      <ConfirmModal
        isOpen={isConfirmDeleteModalOpen}
        kind={kinds.DANGER}
        title={translate('DeleteSelectedEpisodeFiles')}
        message={
          <>
            <div>{translate('DeleteSelectedEpisodeFilesHelpText')}</div>

            <div className={styles.deleteFilesMessage}>
              {translate('DeleteSelectedEpisodeFilesCount', {
                episodeFileCount: totalDeleteEpisodeFileCount,
                size: formatBytes(totalDeleteEpisodeFileSize),
              })}
            </div>
          </>
        }
        confirmLabel={translate('Delete')}
        onConfirm={handleConfirmDelete}
        onCancel={handleConfirmDeleteModalClose}
      />
    </ModalContent>
  );
}

function InteractiveImportModalContent(
  props: InteractiveImportModalContentProps
) {
  const filterExistingFiles = filterExistingFilesStore((state) => state);

  const {
    downloadIds,
    isDownloadMatches,
    episodeIds,
    seriesId,
    seasonNumber,
    folder,
    optionsStore = interactiveImportOptionsStore,
  } = props;

  const isManageEpisodes = seriesId != null && !downloadIds;

  const [activeTab, setActiveTab] = useState<InteractiveImportTab>('all');
  const [pinnedItemIds, setPinnedItemIds] = useState<Set<number>>(
    () => new Set()
  );
  const [savedItemIds, setSavedItemIds] = useState<Set<number>>(
    () => new Set()
  );

  const { data, originalItems, isFetching, isFetched, error } =
    useInteractiveImport(
      {
        downloadIds,
        seriesId,
        seasonNumber,
        folder,
        filterExistingFiles,
        downloadMatches: isDownloadMatches,
        episodeIds,
      },
      optionsStore
    );

  const downloadIdsKey = downloadIds?.join(',') ?? '';

  useEffect(() => {
    setPinnedItemIds(new Set());
    setSavedItemIds(new Set());
    setActiveTab((currentTab) =>
      !isManageEpisodes && currentTab === 'unsaved' ? 'all' : currentTab
    );
  }, [
    isManageEpisodes,
    downloadIdsKey,
    seriesId,
    seasonNumber,
    folder,
    filterExistingFiles,
  ]);

  useEffect(() => {
    const incomingSavedIds = data.reduce<number[]>((acc, item) => {
      if (item.episodeFileId) {
        acc.push(item.id);
      }

      return acc;
    }, []);

    if (!incomingSavedIds.length) {
      return;
    }

    setSavedItemIds((prev) => {
      if (incomingSavedIds.every((id) => prev.has(id))) {
        return prev;
      }

      const next = new Set(prev);

      incomingSavedIds.forEach((id) => next.add(id));

      return next;
    });
  }, [data]);

  const isSavedItem = useCallback(
    (item: InteractiveImport) =>
      Boolean(item.episodeFileId) || savedItemIds.has(item.id),
    [savedItemIds]
  );

  const unmatchedCount = useMemo(() => {
    return data.reduce(
      (count, item) => count + (hasEpisodeMatch(item) ? 0 : 1),
      0
    );
  }, [data]);

  const unsavedCount = useMemo(() => {
    if (!isManageEpisodes) {
      return 0;
    }

    return data.reduce(
      (count, item) =>
        count + (hasEpisodeMatch(item) && !isSavedItem(item) ? 1 : 0),
      0
    );
  }, [data, isManageEpisodes, isSavedItem]);

  const visibleItems = useMemo(() => {
    if (activeTab === 'all') {
      return data;
    }

    if (activeTab === 'unmatched') {
      return data.filter(
        (item) => !hasEpisodeMatch(item) || pinnedItemIds.has(item.id)
      );
    }

    return data.filter(
      (item) =>
        (hasEpisodeMatch(item) && !isSavedItem(item)) ||
        pinnedItemIds.has(item.id)
    );
  }, [activeTab, data, isSavedItem, pinnedItemIds]);

  const handleTabChange = useCallback((tab: InteractiveImportTab) => {
    setActiveTab(tab);
    setPinnedItemIds(new Set());
  }, []);

  const handlePinItems = useCallback(
    (ids: number[]) => {
      if (activeTab === 'all' || !ids.length) {
        return;
      }

      setPinnedItemIds((prev) => {
        if (ids.every((id) => prev.has(id))) {
          return prev;
        }

        const next = new Set(prev);

        ids.forEach((id) => next.add(id));

        return next;
      });
    },
    [activeTab]
  );

  return (
    <SelectProvider<InteractiveImport> items={visibleItems}>
      <InteractiveImportModalContentInner
        {...props}
        items={data}
        visibleItems={visibleItems}
        originalItems={originalItems}
        isFetching={isFetching}
        isPopulated={isFetched}
        error={error}
        isManageEpisodes={isManageEpisodes}
        activeTab={activeTab}
        unmatchedCount={unmatchedCount}
        unsavedCount={unsavedCount}
        onTabChange={handleTabChange}
        onPinItems={handlePinItems}
      />
    </SelectProvider>
  );
}

export default InteractiveImportModalContent;
