import { ActionIcon, TextInput } from "@mantine/core";
import { IconSearch } from "@tabler/icons-react";
import { useState } from "react";

const DEFAULT_SEARCH_TEXT = "Szukaj...";

type SearchInputProps = {
    setSearchFilterValue: (value: string) => void;
    placeholderText?: string;
}

const SearchInput = (props: SearchInputProps) => {
    const placeholder = props.placeholderText ?? DEFAULT_SEARCH_TEXT;
    const [searchValue, setSearchValue] = useState<string>("");

    const handleSearch = () => {
        props.setSearchFilterValue(searchValue.trim());
    }


    return (
        <TextInput
            radius="xl"
            size="sm"
            leftSection={
                <ActionIcon
                    onClick={handleSearch}
                    variant="white"
                >
                    <IconSearch size={20} />
                </ActionIcon>
            }
            placeholder={placeholder}
            value={searchValue}
            onChange={(event) => {
                setSearchValue(event.currentTarget.value);
            }}
            onKeyDown={(event) => {
                if (event.key === "Enter")
                    handleSearch();
            }}
        />
    )
}

export default SearchInput;