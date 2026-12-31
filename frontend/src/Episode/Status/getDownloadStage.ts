import DownloadProtocol from 'DownloadClient/DownloadProtocol';
import type { QueueStatusSource } from './getQueueItemStatus';

export type DownloadStageName =
  | 'Grab'
  | 'Metadata'
  | 'Download'
  | 'Import'
  | 'Done';

export interface DownloadStage {
  stages: DownloadStageName[];
  current: DownloadStageName;
}

// Only torrents have to fetch metadata before they can download
function getStages(protocol?: DownloadProtocol): DownloadStageName[] {
  return protocol === 'usenet'
    ? ['Grab', 'Download', 'Import', 'Done']
    : ['Grab', 'Metadata', 'Download', 'Import', 'Done'];
}

function getCurrentStage({
  protocol,
  status,
  statusDetail,
  displayStatus,
  trackedDownloadState,
  size,
}: QueueStatusSource): DownloadStageName | undefined {
  if (trackedDownloadState === 'imported') {
    return 'Done';
  }

  // Held back by Sonarr, so it hasn't been grabbed yet
  if (
    status === 'delay' ||
    status === 'fallback' ||
    status === 'downloadClientUnavailable'
  ) {
    return 'Grab';
  }

  if (displayStatus === 'unknown') {
    return undefined;
  }

  if (displayStatus === 'downloadFailed') {
    return 'Download';
  }

  if (statusDetail === 'fetchingMetadata' || statusDetail === 'dhtDisabled') {
    return 'Metadata';
  }

  if (status === 'completed' || statusDetail === 'pathError') {
    return 'Import';
  }

  // A torrent's size is part of its metadata
  return !size && protocol === 'torrent' ? 'Metadata' : 'Download';
}

function getDownloadStage(item: QueueStatusSource): DownloadStage | undefined {
  const current = getCurrentStage(item);

  return current ? { stages: getStages(item.protocol), current } : undefined;
}

export default getDownloadStage;
