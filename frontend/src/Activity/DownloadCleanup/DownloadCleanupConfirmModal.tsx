import React, { useCallback, useEffect } from 'react';
import Alert from 'Components/Alert';
import Button from 'Components/Link/Button';
import LoadingIndicator from 'Components/Loading/LoadingIndicator';
import Modal from 'Components/Modal/Modal';
import ModalBody from 'Components/Modal/ModalBody';
import ModalContent from 'Components/Modal/ModalContent';
import ModalFooter from 'Components/Modal/ModalFooter';
import ModalHeader from 'Components/Modal/ModalHeader';
import { kinds, sizes } from 'Helpers/Props';
import formatBytes from 'Utilities/Number/formatBytes';
import getErrorMessage from 'Utilities/Object/getErrorMessage';
import translate from 'Utilities/String/translate';
import DownloadCleanupFileList from './DownloadCleanupFileList';
import {
  CleanupDownload,
  useDownloadCleanupPreview,
} from './useDownloadCleanup';
import styles from './DownloadCleanupConfirmModal.module.css';

const NO_DOWNLOADS: CleanupDownload[] = [];

function getClientEffect({ clientName, isSeeding, ratio }: CleanupDownload) {
  if (!clientName) {
    return translate('DownloadCleanupConfirmDirect');
  }

  return isSeeding
    ? translate('DownloadCleanupConfirmStopsSeeding', {
        clientName,
        ratio: (ratio ?? 0).toFixed(2),
      })
    : translate('DownloadCleanupConfirmThroughClient', { clientName });
}

function getFrees(bytes: number) {
  return bytes
    ? translate('DownloadCleanupConfirmFrees', { size: formatBytes(bytes) })
    : translate('DownloadCleanupConfirmFreesNothing');
}

interface DownloadCleanupConfirmModalContentProps {
  scanId: string;
  downloadIds: string[];
  onConfirm: (downloadIds: string[]) => void;
  onModalClose: () => void;
}

function DownloadCleanupConfirmModalContent({
  scanId,
  downloadIds,
  onConfirm,
  onModalClose,
}: DownloadCleanupConfirmModalContentProps) {
  const { mutate, data, error } = useDownloadCleanupPreview();
  const downloads = data?.downloads ?? NO_DOWNLOADS;

  useEffect(() => {
    mutate({ scanId, downloadIds });
  }, [scanId, downloadIds, mutate]);

  // Only what is listed here is sent
  const handleConfirmPress = useCallback(
    () => onConfirm(downloads.map(({ id }) => id)),
    [downloads, onConfirm]
  );

  return (
    <ModalContent onModalClose={onModalClose}>
      <ModalHeader>{translate('DownloadCleanupConfirmTitle')}</ModalHeader>

      <ModalBody>
        {!data && !error ? <LoadingIndicator /> : null}

        {error ? (
          <Alert kind={kinds.DANGER}>
            {translate('DownloadCleanupPreviewError', {
              message: getErrorMessage(error),
            })}
          </Alert>
        ) : null}

        {data ? (
          <>
            <Alert kind={kinds.WARNING}>
              <strong>{getFrees(data.bytesFreed)}</strong>
              <div>{translate('DownloadCleanupConfirmPermanent')}</div>
              <div>{translate('DownloadCleanupConfirmChecking')}</div>
            </Alert>

            {downloads.map((download) => (
              <section key={download.id} className={styles.download}>
                <h3 className={styles.path}>{download.path}</h3>
                <div>{getClientEffect(download)}</div>
                <div>{getFrees(download.bytesFreed)}</div>
                <DownloadCleanupFileList files={download.files} />
              </section>
            ))}
          </>
        ) : null}
      </ModalBody>

      <ModalFooter>
        <Button onPress={onModalClose}>{translate('Cancel')}</Button>

        <Button
          kind={kinds.DANGER}
          isDisabled={!downloads.length}
          onPress={handleConfirmPress}
        >
          {downloads.length === 1
            ? translate('DownloadCleanupConfirmButtonOne')
            : translate('DownloadCleanupConfirmButton', {
                count: downloads.length,
              })}
        </Button>
      </ModalFooter>
    </ModalContent>
  );
}

interface DownloadCleanupConfirmModalProps
  extends DownloadCleanupConfirmModalContentProps {
  isOpen: boolean;
}

function DownloadCleanupConfirmModal({
  isOpen,
  ...otherProps
}: DownloadCleanupConfirmModalProps) {
  return (
    <Modal
      isOpen={isOpen}
      size={sizes.LARGE}
      onModalClose={otherProps.onModalClose}
    >
      <DownloadCleanupConfirmModalContent {...otherProps} />
    </Modal>
  );
}

export default DownloadCleanupConfirmModal;
