import { Group, Stack } from "@mantine/core";
import { TeaType } from "../../types/enums";
import TeaTypeChooserSet from "./TeaTypeChooserSet";
import SearchInput from "../FilterComponents/SearchInput";

type TeaListFilterProps = {
    selectedTeaType: TeaType | null;
    onTeaTypeChange: (teaType: TeaType | null) => void;
    onSelectedTeaNameChange: (name: string | null) => void;
};


const TeaListFilter = (props: TeaListFilterProps) => {
    return (
        <Group gap="md" justify="space-between">
            <TeaTypeChooserSet
                selectedTeaType={props.selectedTeaType}
                onTeaTypeChange={props.onTeaTypeChange}
            />

            <SearchInput
                setSearchFilterValue={props.onSelectedTeaNameChange}
            />
        </Group>
    );
}
export default TeaListFilter;