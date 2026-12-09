import { Loader, Pagination, SimpleGrid, Stack, Tabs, Text, Title } from "@mantine/core";
import { useGetPendingRequestsQuery, useGetUserRequestsQuery } from "../../services/teaApi";
import { useAppSelector } from "../../store/hooks"
import { useState } from "react";
import PublishRequest from "./RequestItems/PublishRequest";

const PAGE_SIZE = 50;

enum RequestType {
    PublishRequest = "publishRequest"
}

type RequestsViewProps = {
    isViewPending: boolean
}

const RequestsView = (props: RequestsViewProps) => {
    //FOR ADDING NEW REQUEST TYPE
    //Add to enum
    //Add new query -> add it to switch
    //Add what is needed to <Tab>
    //Add case to renderRequests
    const [currentPage, setCurrentPage] = useState<number>(1);

    const queryParams = {
        page: currentPage,
        pageSize: PAGE_SIZE
    }

    const user = useAppSelector((state) => state.auth.user);

    const [activeTab, setActiveTab] = useState<RequestType>(RequestType.PublishRequest);

    const pendingRequestQuery = useGetPendingRequestsQuery(queryParams, { skip: activeTab !== RequestType.PublishRequest || !props.isViewPending }); //TODO FUTURE remember to make it more universal, right now it's a mess

    const userRequestQuery = useGetUserRequestsQuery(queryParams, { skip: activeTab !== RequestType.PublishRequest || props.isViewPending })

    const {
        data: paginatedRequestData,
        error: fetchingError,
        isLoading
    } = props.isViewPending ? pendingRequestQuery : userRequestQuery;

    if (isLoading) return <Loader />

    if (fetchingError) return <Text c="red">Fetching error</Text>

    if (!paginatedRequestData) return <></>;

    const requests = paginatedRequestData?.items ?? [];

    const renderRequests = (type: RequestType) => {
        switch (type) {
            case RequestType.PublishRequest:
                return (
                    <>
                        {requests.map((request) => {
                            return <PublishRequest key={request.id} publishRequestData={request} isViewPending={props.isViewPending} />
                        })}
                    </>
                );

            default:
                return <></>;
        }
    }

    return (
        <Stack>
            <Title order={3}>{props.isViewPending ? "Rozwiązywanie próśb" : "Moje prośby"}</Title>

            <Text c="dimmed" size="sm">
                Znalezionych zgłoszeń: {paginatedRequestData?.totalCount ?? 0}
            </Text>

            <Tabs defaultValue={RequestType.PublishRequest} variant="default" color="teaGreen">
                <Tabs.List grow>
                    <Tabs.Tab value={RequestType.PublishRequest}>Upublicznienie herbat</Tabs.Tab>
                </Tabs.List>

                <Tabs.Panel value={RequestType.PublishRequest} pt="lg">
                    <SimpleGrid
                        cols={1}
                        spacing="sm"
                        verticalSpacing="md"
                    >
                        {renderRequests(RequestType.PublishRequest)}
                    </SimpleGrid>
                </Tabs.Panel>
            </Tabs>

            {paginatedRequestData && paginatedRequestData.totalPages > 1 && (
                <Pagination
                    value={currentPage}
                    onChange={setCurrentPage}
                    total={paginatedRequestData.totalPages}
                    color="teaGreen.7"
                    mt="md"
                    mx="auto"
                />
            )}

        </Stack>
    )
}

export default RequestsView