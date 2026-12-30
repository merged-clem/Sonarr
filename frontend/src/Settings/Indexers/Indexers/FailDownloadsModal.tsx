import React, { useCallback, useState } from 'react';
import FormInput from 'Components/Form/FormInput';
import FormLabel from 'Components/Form/FormLabel';
import FormRow from 'Components/Form/FormRow';
import Button from 'Components/Link/Button';
import Modal from 'Components/Modal/Modal';
import ModalBody from 'Components/Modal/ModalBody';
import ModalContent from 'Components/Modal/ModalContent';
import ModalFooter from 'Components/Modal/ModalFooter';
import ModalHeader from 'Components/Modal/ModalHeader';
import { inputTypes, kinds, sizes } from 'Helpers/Props';
import { CheckInputChanged } from 'typings/inputs';
import translate from 'Utilities/String/translate';
import { FAIL_DOWNLOADS } from '../failDownloads';
import styles from './FailDownloadsModal.module.css';

interface FailDownloadsModalContentProps {
  count: number;
  onSave: (failDownloads: number[]) => void;
  onModalClose: () => void;
}

function FailDownloadsModalContent({
  count,
  onSave,
  onModalClose,
}: FailDownloadsModalContentProps) {
  // The two file types that catch fake releases, user extensions need their own setup
  const [values, setValues] = useState([0, 1]);

  const handleChange = useCallback(({ name, value }: CheckInputChanged) => {
    const option = Number(name);

    setValues((current) =>
      value
        ? [...current.filter((v) => v !== option), option].sort()
        : current.filter((v) => v !== option)
    );
  }, []);

  const handleSavePress = useCallback(() => {
    onSave(values);
    onModalClose();
  }, [values, onSave, onModalClose]);

  return (
    <ModalContent onModalClose={onModalClose}>
      <ModalHeader>{translate('SetFailDownloads')}</ModalHeader>
      <ModalBody>
        <p>{translate('SetFailDownloadsHelp', { count })}</p>

        {FAIL_DOWNLOADS.map(({ value, label }) => (
          <FormRow key={value}>
            <FormLabel>{translate(label)}</FormLabel>

            <FormInput
              type={inputTypes.CHECK}
              name={String(value)}
              value={values.includes(value)}
              onChange={handleChange}
            />
          </FormRow>
        ))}

        <p className={styles.note}>
          {translate('SetFailDownloadsProwlarrNote')}
        </p>
      </ModalBody>

      <ModalFooter>
        <Button onPress={onModalClose}>{translate('Cancel')}</Button>

        <Button
          kind={values.length ? kinds.PRIMARY : kinds.DANGER}
          onPress={handleSavePress}
        >
          {translate(values.length ? 'ApplyChanges' : 'TurnOffFailDownloads')}
        </Button>
      </ModalFooter>
    </ModalContent>
  );
}

interface FailDownloadsModalProps extends FailDownloadsModalContentProps {
  isOpen: boolean;
}

function FailDownloadsModal({ isOpen, ...props }: FailDownloadsModalProps) {
  return (
    <Modal
      isOpen={isOpen}
      size={sizes.MEDIUM}
      onModalClose={props.onModalClose}
    >
      <FailDownloadsModalContent {...props} />
    </Modal>
  );
}

export default FailDownloadsModal;
