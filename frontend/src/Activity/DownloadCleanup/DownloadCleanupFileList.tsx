import React from 'react';
import formatBytes from 'Utilities/Number/formatBytes';
import translate from 'Utilities/String/translate';
import { CleanupFile } from './useDownloadCleanup';
import styles from './DownloadCleanupFileList.module.css';

function getDetail({ status, libraryPath }: CleanupFile) {
  switch (status) {
    case 'linked':
      return `${translate('DownloadCleanupStatusLinked')}: ${libraryPath}`;
    case 'copy':
      return `${translate('DownloadCleanupStatusCopy')}: ${libraryPath}`;
    case 'extra':
      return translate('DownloadCleanupFileExtra');
    case 'notInLibrary':
      return translate('DownloadCleanupStatusNotInLibrary');
    case 'incomplete':
      return translate('DownloadCleanupStatusDownloading');
    default:
      return translate('DownloadCleanupStatusNeedsChecking');
  }
}

function DownloadCleanupFileList({ files }: { files: CleanupFile[] }) {
  return (
    <ul className={styles.files}>
      {files.map((file) => (
        <li key={file.relativePath} className={styles.file}>
          <span>{file.relativePath}</span>
          <span className={styles.size}>{formatBytes(file.size)}</span>
          <span className={styles.detail}>{getDetail(file)}</span>
        </li>
      ))}
    </ul>
  );
}

export default DownloadCleanupFileList;
