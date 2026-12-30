import React, { useCallback, useState } from 'react';
import CheckInput from 'Components/Form/CheckInput';
import PathInput from 'Components/Form/PathInput';
import Button from 'Components/Link/Button';
import { CheckInputChanged, InputChanged } from 'typings/inputs';
import translate from 'Utilities/String/translate';
import { setDownloadCleanupOptions } from './downloadCleanupOptionsStore';
import styles from './DownloadCleanupFolders.module.css';

interface LibraryFolderProps {
  path: string;
  isSelected: boolean;
  onChange: (path: string, isSelected: boolean) => void;
}

function LibraryFolder({ path, isSelected, onChange }: LibraryFolderProps) {
  const handleChange = useCallback(
    ({ value }: CheckInputChanged) => onChange(path, value),
    [path, onChange]
  );

  const handlePress = useCallback(
    () => onChange(path, !isSelected),
    [path, isSelected, onChange]
  );

  return (
    <div className={styles.libraryFolder}>
      <CheckInput
        containerClassName={styles.check}
        name={path}
        ariaLabel={path}
        value={isSelected}
        onChange={handleChange}
      />
      <span className={styles.path} onClick={handlePress}>
        {path}
      </span>
    </div>
  );
}

interface DownloadCleanupFoldersProps {
  downloadsFolder: string;
  libraryFolders: string[];
  suggestedFolders: string[];
}

function DownloadCleanupFolders({
  downloadsFolder,
  libraryFolders,
  suggestedFolders,
}: DownloadCleanupFoldersProps) {
  const [newFolder, setNewFolder] = useState('');

  const handleDownloadsFolderChange = useCallback(
    ({ value }: InputChanged<string>) => {
      setDownloadCleanupOptions({ downloadsFolder: value });
    },
    []
  );

  const handleLibraryFolderChange = useCallback(
    (path: string, isSelected: boolean) => {
      const others = libraryFolders.filter((folder) => folder !== path);

      setDownloadCleanupOptions({
        libraryFolders: isSelected ? [...others, path] : others,
      });
    },
    [libraryFolders]
  );

  const handleNewFolderChange = useCallback(
    ({ value }: InputChanged<string>) => setNewFolder(value),
    []
  );

  const handleAddPress = useCallback(() => {
    handleLibraryFolderChange(newFolder.replace(/(.)\/+$/, '$1'), true);
    setNewFolder('');
  }, [newFolder, handleLibraryFolderChange]);

  const folders = [...new Set([...suggestedFolders, ...libraryFolders])];

  return (
    <div className={styles.folders}>
      <div className={styles.group}>
        <span className={styles.label}>
          {translate('DownloadCleanupDownloadsFolder')}
        </span>
        <PathInput
          name="downloadsFolder"
          value={downloadsFolder}
          includeFiles={false}
          onChange={handleDownloadsFolderChange}
        />
      </div>

      <div className={styles.group}>
        <span className={styles.label}>
          {translate('DownloadCleanupLibraryFolders')}
        </span>
        <div className={styles.libraryFolders}>
          {folders.map((path) => (
            <LibraryFolder
              key={path}
              path={path}
              isSelected={libraryFolders.includes(path)}
              onChange={handleLibraryFolderChange}
            />
          ))}
        </div>
        <div className={styles.addFolder}>
          <PathInput
            className={styles.addFolderInput}
            name="newFolder"
            value={newFolder}
            includeFiles={false}
            onChange={handleNewFolderChange}
          />
          <Button isDisabled={!newFolder} onPress={handleAddPress}>
            {translate('DownloadCleanupAddFolder')}
          </Button>
        </div>
        <span className={styles.help}>
          {translate('DownloadCleanupLibraryFoldersHelpText')}
        </span>
      </div>
    </div>
  );
}

export default DownloadCleanupFolders;
